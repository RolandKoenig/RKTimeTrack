# Plan: Fix the current week in the first days of January

## Root cause

- `GermanCalendarWeekUtil.GetCalendarWeek` returns the week number and a `nextYear` flag. The flag covers
  days in late December which belong to week 1 of the next year. The opposite case is missing: January 1 to 3
  can belong to week 52 or 53 of the **previous** year.
- `GetWeek_UseCases.GetCurrentWeek` therefore combines week 53 with the year of the current date (2027).
- `CorrectLastWeekOfTheYear` does not catch this, because it only handles years whose December 31 is in week 1.
  December 31, 2027 is in week 52.
- `GetDateOfMonday(2027, 53)` then counts 52 weeks on from week 1 of 2027 and returns 2028-01-03.

Reproduced with the current code:

| Date | Actual | Monday of the shown week | Expected |
|---|---|---|---|
| 2026-12-31 | 2026 / 53 | 2026-12-28 | 2026 / 53 |
| 2027-01-01 to 2027-01-03 | 2027 / 53 | 2028-01-03 | 2026 / 53 |
| 2027-01-04 | 2027 / 1 | 2027-01-04 | 2027 / 1 |
| 2022-01-01 | 2022 / 52 | 2022-12-26 | 2021 / 52 |

Compared with `System.Globalization.ISOWeek` for every day from 2000 to 2099: week numbers and Mondays are always
correct. The year is wrong on 83 days, all of them between January 1 and 3.

## Decisions

- Use `System.Globalization.ISOWeek` in `GetCalendarWeek`. German calendar weeks follow ISO 8601, and
  `ISOWeek.GetYear` handles both ends of the year.
- Replace `out bool nextYear` with `out int calendarWeekYear`, so callers no longer derive the year themselves.
- Leave `GetDateOfMonday` and the frontend unchanged. The frontend only displays the year and week from the backend.

## Steps

1. **Tests first** (they must fail before the fix)
   - UI test in `UiTests/TimeTrackingPage_UrlNavigationTests.cs`: set `TimeProviderMock` and open the root page.
     Expect these headings:
     - 2026-12-31, 2027-01-01 and 2027-01-03: "Year 2026, Week 53"
     - 2027-01-04: "Year 2027, Week 1"
     - 2024-12-30: "Year 2025, Week 1" (guards the case which already works)
   - UI test: on 2027-01-02 the selected day is 2027-01-02. `WebHostServerFixture` sets the browser clock to the
     fixed `MockedStartTimestamp`, so change it to use the current time of `TimeProviderMock`.
   - Add 2027-01-01, 2027-01-03 and 2027-01-04 to `GetCurrentWeek_WhichWasNeverAccessedBefore` in
     `IntegrationTests/WeekApiTests.cs`. It checks that the returned week contains the current day.
   - Unit tests in `GermanCalendarWeekUtilTests.cs`: change the expectation from `nextYear` to the year and add
     2022-01-01 (2021 / 52), 2027-01-01 and 2027-01-03 (2026 / 53), 2027-01-04 (2027 / 1). Add a round trip over
     2000 to 2099: the week starting at `GetDateOfMonday(year, week)` contains the original date.
2. **Fix** `src/RolandK.TimeTrack.Application/Util/GermanCalendarWeekUtil.cs` as described in "Decisions".
3. **Adapt the callers**
   - `GetWeek_UseCases.cs`: take the year from `GetCalendarWeek`. Remove the `CorrectLastWeekOfTheYear` call from
     `GetCurrentWeekAsync`, as it is no longer needed there. Keep it in `GetWeekAsync`.
   - `GetYearMetadata_UseCase.cs`: only the discarded `out` parameter, no change in behavior.
   - Test helpers in `DayEntryEditView_FullEditTests.cs`, `DayEntryEditView_DictateDescriptionTests.cs` and
     `TimeTrackingPage_ThrottledUpdateTests.cs`.
4. **Verify**
   - `dotnet build RolandK.TimeTrack.slnx`
   - `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`

## Production data

Entries made on the start page between 2027-01-01 and the fix are stored on days from 2028-01-03 to 2028-01-09.
The fix does not move them, and they are included in the export.

- Check `/timetracking/2028/1` in production. Re-enter any entries found there in `/timetracking/2026/53`, then
  delete them from the 2028 week.
- No automatic migration: at most one week is affected, and the intended day is best confirmed by the user.
- Until the fix is deployed, use `/timetracking/2026/53` directly.

## Out of scope

- `GET /api/ui/week/2027/53` still returns days of January 2028, because the API does not reject a week 53 that does
  not exist. The frontend already limits the week in the URL to the last week of the year.
- The current day is determined in UTC, so the week changes at 01:00 German time on Mondays in winter (02:00 in summer).
