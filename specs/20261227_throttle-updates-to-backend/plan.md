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
2. **Flush ordering**: On day/week/page change, a pending update is sent immediately and
   navigation waits for it to complete before fetching the new week / leaving the page.
   The UI never shows stale data overwriting unsaved changes.
3. **Overlapping updates**: Updates are serialized through a promise chain, so the backend
   always ends up with the latest state (no out-of-order overwrites).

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

### Step 2: Flush on day change

Make `selectMonday`...`selectSunday` async and `await flushPendingUpdate()` before
switching `selectedDay`. This sends a pending update for the previously selected day
immediately, before the user starts editing another day.

### Step 3: Flush on week/page change via router guard

Add a `router.beforeEach` guard in `src/router/index.ts`:

- If `from.name` is `TimeTracking` or `TimeTrackingWeek` (i.e. the user leaves a time
  tracking route - covers week navigation via `WeekDaySelectionView`, browser
  back/forward, and page changes to `/topics`): `await useTimeTrackingStore().flushPendingUpdate()`
  before the navigation is confirmed.
- Because guards run before the route object updates, this flush strictly precedes
  `fetchWeekFromRoute()` in `TimeTrackingPage.vue`, guaranteeing the backend has the
  update before the new week is fetched.
- Pinia 3.0.4 is installed before the router in `main.ts` and supports `inject()` in
  setup stores with app context, so `useTimeTrackingStore()` (which injects
  `TimeTrackClient`) works inside the guard. No import cycle: the store does not
  import the router.

### Step 4: Test infrastructure - count update calls

Extend `IFileBasedTimeTrackingRepositoryTestInterface` (in
`RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter.Testing`) with an update
call counter, e.g. `int GetUpdateCallCount()`, incremented by the file-based
repository adapter on every `UpdateDayAsync` call and reset in `ResetRepository()`.
This enables precise assertions ("exactly one update after a burst of edits") in
Playwright tests instead of timing-based guesses.

### Step 5: Tests

New Playwright UI test file
`src/RolandK.TimeTrack.Service.Tests/UiTests/TimeTrackingPage_ThrottledUpdateTests.cs`:

1. **Debounce**: perform several edits (category, name, effort, description) in rapid
   succession (< 1 s apart) -> exactly 1 update call, arriving ~1 s after the last
   edit; stored data contains all edits.
2. **Maximum wait**: perform edits continuously over > 5 s (e.g. click the effort
   spin button every ~800 ms for 6 s) -> an update is fired at ~5 s despite no 1 s
   quiet period; edits after the cap start a new burst.
3. **Day change flush**: edit, then select another day -> the pending update is sent
   immediately (update call count increases without waiting 1 s) and the previously
   edited day's data is stored correctly.
4. **Week change flush**: edit, then navigate one week back/forward -> the pending
   update completes before the new week is displayed; stored data is correct.
5. **Page change flush**: edit, then navigate to the Topics page -> the pending
   update is sent.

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
