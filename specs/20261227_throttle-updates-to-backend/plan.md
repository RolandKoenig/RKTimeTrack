# Implementation Plan: Throttle updates to backend

## Issue

Frontend changes (category, name, effort, description, ...) currently trigger an instant
`updateDay` call to the backend. Desired behavior:

- Wait 1 second after the last change before sending the update (debounce).
- Each further change resets the 1-second wait.
- If the first change and subsequent changes span more than 5 seconds without a backend
  update, trigger the update anyway (maximum wait).
- If the user changes the selected day, the week or the page, trigger a pending update
  immediately.

## Current state

- `src/RolandK.TimeTrack.Service/ClientApp/src/stores/time-tracking-store.ts`
  - Deep `watch` on `selectedDay` (line ~108) calls `timeTrackClient.updateDay(...)`
    instantly on every change. Guard `newValue !== oldValue` skips pure day-selection
    changes. `isDayValid()` prevents sending invalid days.
  - `selectMonday`...`selectSunday` switch `selectedDay` (day change).
  - `fetchWeek`/`fetchCurrentWeek` -> `wrapWeekFetchCall` replace `currentWeek` and
    `selectedDay` with fresh backend data (week change).
- `src/RolandK.TimeTrack.Service/ClientApp/src/views/TimeTrackingPage.vue`
  - Route watch calls `fetchWeekFromRoute()` on week/route changes.
- `src/RolandK.TimeTrack.Service/ClientApp/src/router/index.ts`
  - Routes: `/` (TimeTracking), `/timetracking/:year/:week` (TimeTrackingWeek),
    `/topics` (Topics). Navigating to `/topics` unmounts `TimeTrackingPage`, so its
    route watch cannot be relied on for a "page change" flush.
- UI tests (`src/RolandK.TimeTrack.Service.Tests/UiTests/`) use a real file-based
  repository (reset per test) and poll the stored data via `TestUtil.TryXTimesAsync`
  (typically `times: 200, delay: 10ms` ~= 2 s budget). The test interface
  `IFileBasedTimeTrackingRepositoryTestInterface` currently only offers
  `ResetRepository()`.

## Decisions (confirmed with stakeholder)

1. **Scope**: ALL changes that currently trigger `updateDay` are throttled (category,
   name, effort, description, but also day type, billed effort, billing multiplier,
   adding/deleting/copying entries) - one consistent mechanism via the existing deep watch.
2. **Flush ordering**: On day/week/page change, a pending update is sent immediately. For
   week/page changes, navigation waits for it to complete before fetching the new week /
   leaving the page (day change: see decision 4).
   The UI never shows stale data overwriting unsaved changes.
3. **Overlapping updates**: Updates are serialized through a promise chain, so the backend
   always ends up with the latest state (no out-of-order overwrites).
4. **Day change does not wait**: On day change the pending update is triggered immediately
   (fire-and-forget) and the day is switched instantly. Week/page changes still await the
   flush (prevents the following week fetch from overtaking the update).
5. **Tab close / reload**: Pending updates are flushed on `pagehide` and
   `visibilitychange` (hidden) using `fetch` with `keepalive: true`; a `beforeunload`
   warning is shown while an update is pending or in flight.
6. **Testing**: Exact timing logic is unit tested with Vitest fake timers; Playwright covers
   flush behavior and loose debounce/cap smoke tests. Update calls are counted in
   Playwright via `page.Request` (no production code changes for counting).
7. **No "unsaved changes" indicator** in the UI (out of scope).

## Implementation steps

### Step 1: Throttle logic in `time-tracking-store.ts`

Replace the instant `updateDay` call in the deep `selectedDay` watch with a
schedule/flush mechanism. New private state in the store:

- `pendingSnapshot: TimeTrackingDay | null` - backend model of the day with unsaved
  changes (snapshot taken at schedule time, only when `isDayValid()` passes).
- `burstStartTimestamp: number | null` - timestamp of the first change of the current
  burst (for the 5-second cap).
- `debounceTimer: ReturnType<typeof setTimeout> | null`
- `updateChain: Promise<void>` - promise chain used to serialize updates
  (initialized to `Promise.resolve()`).

Watch handler logic (guards `oldValue` exists, `newValue === oldValue`,
`isDayValid()` stay as they are):

1. On a valid change: `pendingSnapshot = newValue.toBackendModel()`.
2. If `burstStartTimestamp` is null (new burst): set it to `Date.now()`.
3. Compute `elapsed = Date.now() - burstStartTimestamp`:
   - If `elapsed >= 5000`: flush immediately (clear timer, send).
   - Else: (re)set `debounceTimer` to `min(1000, 5000 - elapsed)` ms. The `min` is
     important: a change at t=4.9 s must still fire at t=5.0 s, not at t=5.9 s.
4. On an invalid change: leave pending state and timer untouched (matches today's
   behavior - invalid states are never sent; the last valid snapshot is still sent
   when the timer fires).

New store action `flushPendingUpdate(): Promise<void>`:

1. If `pendingSnapshot` is null: return immediately (no-op).
2. Capture the snapshot, clear `pendingSnapshot`, `burstStartTimestamp` and
   `debounceTimer`.
3. Enqueue the send on the serialization chain:
   `updateChain = updateChain.then(() => sendSnapshot(snapshot))` and return
   `updateChain`.
4. `sendSnapshot` performs `timeTrackClient.updateDay(new UpdateDay_Request(snapshot))`
   with the existing error toast; errors are caught inside `sendSnapshot` so the chain
   never breaks and later updates still run.

The timer callback calls `flushPendingUpdate()` (fire-and-forget; serialization is
handled by the chain). Because the snapshot is a plain data copy taken at schedule
time, later mutations of the UI object cannot corrupt a queued update, and a queued
update always carries the latest valid state at the time it was scheduled.

Expose `flushPendingUpdate` from the store's return object.

Additionally track in-flight updates (e.g. counter or `hasUnsavedChanges()` helper that
returns true while `pendingSnapshot` is set or a send is running) for the `beforeunload`
warning (Step 4).

### Step 2: Flush on day change (fire-and-forget)

In `selectMonday`...`selectSunday` call `flushPendingUpdate()` without awaiting it
(`void flushPendingUpdate()`), then switch `selectedDay` immediately. The functions stay
synchronous. Consistency is guaranteed by the snapshot + serialization chain.

### Step 3: Flush on week/page change via route guards in `TimeTrackingPage.vue`

Use `onBeforeRouteUpdate` (week change, browser back/forward between weeks, `/` <->
`/timetracking/...`) and `onBeforeRouteLeave` (page change, e.g. to `/topics`) in
`TimeTrackingPage.vue`; both `await timeTrackingStore.flushPendingUpdate()`.

- Guards run before the route object updates, so the flush strictly precedes
  `fetchWeekFromRoute()`, guaranteeing the backend has the update before the new week is
  fetched.
- Keeps the router module free of store dependencies (no global `beforeEach` needed).

### Step 4: Flush on tab close / reload

- `main.ts`: pass a custom `http` object to `new TimeTrackClient(undefined, http)` whose
  `fetch` delegates to `window.fetch` with `keepalive: true` added to the `RequestInit`.
  This lets the browser complete the request while the page unloads. The generated
  client is not touched. (Keepalive body limit is 64 KiB - one day is far below that.)
- Register listeners (in the store or `App.vue`):
  - `pagehide` and `visibilitychange` (when `document.visibilityState === 'hidden'`):
    call `flushPendingUpdate()` (fire-and-forget).
  - `beforeunload`: if an update is pending or in flight, call `event.preventDefault()`
    so the browser shows its leave-page confirmation.

### Step 5: Tests

**Vitest unit tests** for the store throttle logic
(`ClientApp/src/stores/__tests__/time-tracking-store.throttle.spec.ts` or similar), using
`vi.useFakeTimers()` and a mocked `TimeTrackClient`:

1. Single change -> no call before 1000 ms, exactly one call at 1000 ms.
2. Changes every 500 ms -> timer is reset, one call 1000 ms after the last change.
3. Continuous changes (e.g. every 800 ms) -> call at exactly 5000 ms after the first
   change; following changes start a new burst.
4. Edge case: change at 4900 ms -> call at 5000 ms (not 5900 ms).
5. Invalid change (negative effort) -> last valid snapshot is sent.
6. `flushPendingUpdate()` sends immediately and clears the timer; no-op without pending
   changes.
7. Serialization: second update is only sent after the first one resolved; a failing
   update shows the toast and does not break the chain.

**Playwright UI tests** in
`src/RolandK.TimeTrack.Service.Tests/UiTests/TimeTrackingPage_ThrottledUpdateTests.cs`.
Count update calls via `page.Request` events filtered on `POST /api/ui/day` (no C#
counter in the repository adapter):

1. **Debounce (smoke)**: several rapid edits (category, name, effort, description) ->
   exactly 1 update request; stored data contains all edits.
2. **Maximum wait (smoke)**: edits continuously over > 5 s -> at least one update request
   before the edits stop (loose timing assertions).
3. **Day change flush**: edit, then select another day -> update request is sent without
   waiting for the debounce; the previously edited day is stored correctly.
4. **Week change flush**: edit, then navigate one week back/forward -> update is stored
   before the new week is displayed.
5. **Page change flush**: edit, then navigate to the Topics page -> update is stored.

Adjust existing UI tests where the 1 s debounce exceeds the current polling budget
(~2 s via `TryXTimesAsync(times: 200, delay: 10ms)`), e.g. in
`DayEntryEditView_FullEditTests.cs` - increase `times`/`delay` so polls cover at
least ~3-4 s.

### Step 6: Build and verify

- `npm run test:unit` in `src/RolandK.TimeTrack.Service/ClientApp`
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`
  (includes the new and adjusted Playwright UI tests)

## Known edge cases (accepted, unchanged from today)

- If an update fails, the error toast is shown and the pending state is already
  cleared - the failed update is not retried (same as today).
- Edits made while a week fetch is in flight (stale object being edited during
  loading) can still produce an update for the previously displayed week; this race
  exists today and is not made worse by throttling.
- The `canCurrentTopicBeInvoiced` watch that zeroes `effortBilled` also mutates the
  selected day and is therefore throttled as well (consistent with decision 1).

## Implementation notes (deviations from the plan)

- The 5-second cap is a second timer (`maxWaitTimer`, started with the first change of a burst) instead of
  `Date.now()` arithmetic. Reason: the UI tests freeze `Date.now()` via `page.Clock.SetFixedTimeAsync`, so
  timestamps would never advance there. The behavior is the same: a change at 4.9 s still fires at 5.0 s.
- Playwright flush tests pause the browser timers (`page.Clock.PauseAtAsync`), so the debounce cannot fire
  and only the flush can have sent the update. The debounce test drives the clock with `RunForAsync`.
- Review follow-up:
  - `wrapWeekFetchCall` awaits `flushPendingUpdate()` before every week fetch, so week changes don't depend
    on router hooks. `TimeTrackingPage.vue` only keeps `onBeforeRouteLeave` for page changes (vue-router moves
    the guards to the new route record when the page component is reused between `/` and `/timetracking/...`).
  - `scheduleUpdate` sends a pending update of another day first, so one day's change can never replace
    another's (e.g. edits during a week load).
  - An update is started synchronously when no other update is running. `beforeunload` only asks the user
    when an update is queued behind another one (those can't be sent after unload); started requests are
    completed by the browser via `keepalive`.
  - `keepalive` is only used for `POST /api/ui/day` (browser limit of ~64 KiB for keepalive request bodies).
  - Store listeners are removed via `onScopeDispose` (`store.$dispose()`).
