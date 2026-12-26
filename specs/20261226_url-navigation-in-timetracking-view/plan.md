# Plan: URL navigation in the TimeTracking view

## Goal
Each calendar week gets its own URL (`/timetracking/{year}/{week}`). `/` keeps showing the current week.
When the user moves between weeks, the URL changes to match. If a URL holds a year or week that is out of range,
the app redirects to the nearest valid one.

## Current state (findings)
- `ClientApp/src/router/index.ts`: there are only two routes, `/` (TimeTracking) and `/topics`.
- `stores/time-tracking-store.ts`: the store loads the current week as soon as it is created (`fetchInitialData()`).
  `fetchWeekBeforeThisWeek` / `fetchWeekAfterThisWeek` load the week directly and never touch the router.
- Backend: `GET /api/ui/week/{year}/{weekNumber}` and `GET /api/ui/year/{year}/metadata` (`maxWeekNumber`) already exist.
- `GetWeek_Request.Validator` and `GetYearMetadata_Request.Validator` check `Year >= 2022` (literal in both places)
  and weeks 1..53.
- The server already returns `index.html` for unknown paths (`IndexPageTests` covers `/some/other/page`), so deep links
  work without backend changes.
- `App.vue` highlights the menu item with `isExactActive`. That would no longer highlight "TimeTracking" on
  `/timetracking/...`.

## Decisions / assumptions
- **Valid year range:** `minYear` = 2022 (the fixed lower bound the validators already use; the stored data is
  not analyzed). `maxYear` = current year + 1 (server time, so tests with a mocked `TimeProvider` work).
  *Open point:* the issue also says "last year in the database + 1". Because there can be no data after the current
  year + 1, the plan uses `currentYear + 1` (clearer, and it matches "one year in advance"). Confirm before you implement.
- **Clamping order:** clamp the year first, then clamp the week to `1..maxWeekNumber(year)`.
- **Redirects use `router.replace`**, so invalid URLs do not stay in the browser history.
- **Week navigation uses `router.push`**, so the browser back and forward buttons move between weeks.
- `/` stays as it is: it shows the current week and keeps the URL `/`. Moving to another week from there pushes
  `/timetracking/{y}/{w}`.
- The selected weekday is not part of the URL (out of scope). It is kept when the week changes, as today.
- Week 53 that really belongs to the next year (`CorrectLastWeekOfTheYear`): the URL is normalized to the
  year and week that the backend returns (`currentWeek.year/weekNumber`).

## Steps
### 1. Backend: provide the valid year range
1. Add `MIN_YEAR = 2022` to `Application/CommonConstants.cs` and use it in `GetWeek_Request.Validator` and
   `GetYearMetadata_Request.Validator` instead of the literal.
2. Add the model `Application/Models/TimeTrackingYearRange.cs` (`MinYear`, `MaxYear`).
3. Add the use case `Application/UseCases/GetYearRange_UseCase.cs`. It uses only `TimeProvider` (no repository access):
   - `MinYear`: `CommonConstants.MIN_YEAR`.
   - `MaxYear`: current year + 1.
4. Register the use case in `Application/ServiceCollectionExtensions.cs`.
5. Add `YearApi.GetYearRangeAsync` and map `GET /api/ui/year/range` in `EndpointRouteBuilderExtensions.cs`
   (with `ProducesResponseType`).
6. Run `swagger.generate.ps1` to regenerate `swagger.yaml` and `time-track-client.generated.ts`.
   Do not edit the client by hand.

### 2. Frontend: routing
1. Add this route to `router/index.ts`:
   ```ts
   { path: '/timetracking/:year(\\d+)/:week(\\d+)', name: 'TimeTrackingWeek', component: TimeTrackingPage }
   ```
   Both routes use the same component instance, and route changes are handled through a watcher (see below).
2. `App.vue`: the "TimeTracking" menu item must also be active on `/timetracking/...`. For example, use
   `isActive` / a check on `route.name` for this item instead of `isExactActive`. Keep the behaviour of the existing
   active-page test.

### 3. Frontend: store refactoring (`time-tracking-store.ts`)
1. Add `loadWeek(year, week)`. It loads the week through `getWeek` and keeps the selected weekday (the logic that the
   `fetchWeek*` functions share today, in one place).
2. Add `getYearRange()`. It caches `/api/ui/year/range` once per session.
3. Add `resolveValidWeek(year, week): Promise<{year, week}>`. It applies the clamping rules
   (`getYearRange` + `getYearMetadata(year).maxWeekNumber`).
4. Change `fetchWeekBeforeThisWeek` / `fetchWeekAfterThisWeek` so that they only work out the target year and week
   (keep the existing week 52/53 logic) and return them. They no longer load the week themselves.
   Alternative: an `onNavigate` callback. The point is that **the router is the only source of truth**.
5. Remove `fetchInitialData()` from the store constructor. The page loads the week now (see step 4). Otherwise the
   current week would always load first, even on deep links.
6. Possibly add `fetchCurrentWeek` (for `/`), and keep it selecting the current weekday.

### 4. Frontend: `TimeTrackingPage.vue` / `WeekDaySelectionView.vue`
1. In `TimeTrackingPage`, `watch(() => route.params, ..., { immediate: true })`:
   - No params (`/`): load the current week (selecting the current day, as `fetchInitialData` does today).
   - With params: parse `year`/`week`, then `resolveValidWeek`. If the result differs from the URL, call
     `router.replace({ name: 'TimeTrackingWeek', params: resolved })` and stop (the watcher fires again).
     Otherwise call `loadWeek`.
   - After loading, if `currentWeek.year/weekNumber` differs from the URL (week 53 correction), call `router.replace`.
2. `WeekDaySelectionView`: the back and forward buttons call `router.push({ name: 'TimeTrackingWeek', params })`
   with the result of the store function. Check the "home" / current-day button (`icon-home`): it navigates to `/`.
3. Keep `isLoading` / `wrapLoadingCall` working. Fast clicking must not cause parallel loads. Ignore route changes
   that arrive while a load is running, or load the latest target afterwards.

### 5. Tests (UI-level first, as AGENTS.md asks)
Playwright tests in `Service.Tests/UiTests/TimeTrackingPageTests.cs` (or a new `TimeTrackingPage_UrlNavigationTests.cs`).
Add a helper `StartPlaywrightSessionOnPageAsync(relativeUrl)` to `WebHostServerFixture`
(a generalization of `StartPlaywrightSessionOnRootPageAsync`):
- `/` shows the current week (based on `MockedStartTimestamp`). The URL stays `/`.
- `/timetracking/{y}/{w}` (a valid week) shows the heading "Year y, Week w".
- Clicking forward or back changes the URL to `/timetracking/...` and updates the heading.
  The browser back button (`page.GoBackAsync`) returns to the previous week.
- Turn of the year: forward from week 52/53 → `/timetracking/{y+1}/1`. Back from week 1 → last week of the year before.
- Invalid week: `/timetracking/{y}/0` → week 1. `/timetracking/{y}/60` → week 52 or 53 (pick a year that has 53 weeks,
  e.g. 2026, and one that has 52).
- Invalid year: below 2022 (e.g. `/timetracking/2000/10`) → `/timetracking/2022/10`. Above → current year + 1
  (based on `MockedStartTimestamp`). No test data needed.
- The menu item "TimeTracking" is active on `/timetracking/...`.

Integration tests (`IntegrationTests/YearApiTests.cs`) for `GET /api/ui/year/range`: returns `MinYear` 2022 and
`MaxYear` current year + 1. Unit tests for `GetYearRange_UseCase` in `Application.Tests`.

Optional: Vitest tests for the pure clamping function, if it is pulled out as a function without dependencies
(e.g. `util/week-navigation-util.ts`).

### 6. Verification
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`
- `npm run test:unit` and `npm run build` in `ClientApp`
- Manual check: deep link reload (F5) on `/timetracking/2025/10`, browser back and forward.

## Affected files (expected)
- `src/RolandK.TimeTrack.Application/Models/TimeTrackingYearRange.cs` (new)
- `src/RolandK.TimeTrack.Application/UseCases/GetYearRange_UseCase.cs` (new)
- `src/RolandK.TimeTrack.Application/ServiceCollectionExtensions.cs`
- `src/RolandK.TimeTrack.Application/CommonConstants.cs`, `UseCases/GetWeek_Request.cs`, `UseCases/GetYearMetadata_Request.cs`
- `src/RolandK.TimeTrack.Service/Api/Ui/YearApi.cs`, `EndpointRouteBuilderExtensions.cs`
- `src/RolandK.TimeTrack.Service/ClientApp/swagger.yaml`, `src/services/time-track-client.generated.ts` (generated)
- `src/RolandK.TimeTrack.Service/ClientApp/src/router/index.ts`
- `src/RolandK.TimeTrack.Service/ClientApp/src/App.vue`
- `src/RolandK.TimeTrack.Service/ClientApp/src/stores/time-tracking-store.ts`
- `src/RolandK.TimeTrack.Service/ClientApp/src/views/TimeTrackingPage.vue`
- `src/RolandK.TimeTrack.Service/ClientApp/src/views/timetracking/WeekDaySelectionView.vue`
- Tests: `Service.Tests/UiTests/...`, `Service.Tests/Util/WebHostServerFixture.cs`,
  `Service.Tests/IntegrationTests/YearApiTests.cs`, `Application.Tests/...`
