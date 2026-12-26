# Plan: Remove the start date from the Topics page and data model

## Goal
Remove the `startDate` property from the topic data model end-to-end:
- The domain model `TimeTrackingTopic` no longer has a start date.
- The API contract (`swagger.yaml` and the generated TypeScript client) no longer exposes `startDate`.
- The Topics page no longer shows a "Start Date" column, and the topic visibility filter only considers the end date.

The end date is **not** touched: the issue only asks to remove the start date.

## Decisions
- **Remove the property completely instead of deprecating it.** The issue describes the start date as unnecessary, so the constructor parameter, the `StartDate` property, the swagger schema entry and all usages are deleted. No migration of stored data is needed, because topics are master data read from a JSON file (or generated) and are not persisted by the time-tracking repository. Existing `topics.json` files that still contain `startDate` keep loading, because System.Text.Json ignores unknown properties by default.
- **Keep `endDate` and the date-based visibility filter.** `getTopicsVisibleAt()` in `topic-store.ts` keeps filtering by end date; only the start-date condition is removed.
- **Regenerate the TypeScript client instead of editing it by hand.** After changing `swagger.yaml`, run `swagger.generate.ps1` so `time-track-client.generated.ts` stays in sync.
- **Delete start-date specific test cases instead of adapting them.** Tests that exist only to verify start-date behavior (e.g. `DeserializeModel_with_start_date`, `PossibleTopicNames_with_topic_with_StartDate_at_today`) are removed. Tests that used a `startDate` argument alongside an `endDate` are updated to drop that argument; if they then only duplicate an existing end-date test, they are removed as well.

## Steps

### 1. Domain model (`RolandK.TimeTrack.Application`)
- In `src/RolandK.TimeTrack.Application/Models/TimeTrackingTopic.cs`:
  - Remove the `DateOnly? startDate = null` constructor parameter.
  - Remove the `public DateOnly? StartDate { get; } = startDate;` property.
- Keep `endDate` unchanged.

### 2. Adapter that constructs topics (`StaticTopicRepositoryAdapter`)
- In `src/RolandK.TimeTrack.StaticTopicRepositoryAdapter/Util/TestDataGenerator.cs`, remove the `startDate:` arguments from all `new TimeTrackingTopic(...)` calls (keep the `endDate:` arguments).
- Clean up the entries whose hidden/visible state depended on the start date:
  - Remove the `ShouldBeHidden-2` entries (start date in the future, end date `+10` days). Without a start date they would become visible, so their names would be wrong and `HiddenCategory-1` would no longer be hidden.
  - Merge the visible entries that become identical (`2-ShouldBeVisible` and `3-ShouldBeVisible` both end at `+5` days) into one, and renumber the remaining visible entries (`3-ShouldBeVisible (With Budget)`).
  - Keep `ShouldBeHidden-1` (end date `-5` days) so hiding by end date is still covered, and `HiddenCategory-1` only contains hidden topics.

### 3. API contract and generated client (`RolandK.TimeTrack.Service`)
- In `src/RolandK.TimeTrack.Service/ClientApp/swagger.yaml`, remove the `startDate` property (including its `description` and `nullable` entries) from the `TimeTrackingTopic` schema.
- Regenerate the client with `swagger.generate.ps1` (do not edit `src/services/time-track-client.generated.ts` by hand).

### 4. Frontend (`ClientApp/src`)
- `src/stores/topic-store.ts`:
  - In `getTopicsVisibleAt()`, remove the `startDate` lookup and the `(!startDate || startDate <= date)` part of the filter, so only the end date determines visibility.
- `src/views/TopicOverviewPage.vue`:
  - Remove the `<Column field="startDate" header="Start Date" ...>` block from the `DataTable`.

### 5. Unit tests (`Application.Tests`)
- In `src/RolandK.TimeTrack.Application.Tests/Models/TimeTrackingTopicTests.cs`:
  - Delete the test `DeserializeModel_with_start_date`.
  - Remove the `startDate` JSON fragment and the `Assert.Equal(new DateOnly(2025, 1, 27), topic[0].StartDate)` assertions.
  - Remove all remaining `Assert.Null(topic[0].StartDate)` lines from the other tests.

### 6. UI tests (`Service.Tests/UiTests`)
- `DayEntryEditView_NameSelectionTests.cs`:
  - Delete the tests `PossibleTopicNames_with_topic_with_StartDate_at_today` and `PossibleTopicNames_with_filtered_topic_name_because_of_StartDate`.
  - Delete `PossibleTopicNames_with_topic_valid_for_current_date`: it tested a start/end date window; without the start date it only duplicates the end-date tests.
- `DayEntryEditView_CategorySelectionTests.cs`:
  - Delete the tests `PossibleTopicCategories_with_category_with_StartDate_at_today`, `PossibleTopicCategories_with_filtered_category_because_of_StartDate` and `PossibleTopicCategories_category_filtered_last_week_because_of_start_date`.
  - Delete `PossibleTopicCategories_with_category_valid_for_current_date` for the same reason as its name-selection counterpart.
  - Keep `PossibleTopicCategories_category_not_filtered_last_week_because_current_day_is_before`.
- Leave the end-date tests (`..._with_EndDate_at_today`, `..._because_of_EndDate`) unchanged.

### 7. Test data
- `testdata/masterdata/topics.json` currently has no `startDate` entries, so no change is needed. If local test data gains a start date during implementation, remove it again.

### 8. Verify
- `npm run build` and `npm run test:unit` in `ClientApp` (type check and Vitest).
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`
- Manual check: open `/topics` and confirm there is no "Start Date" column, and that topics with an `endDate` in the past are still filtered out of the day-entry edit views.

## Out of scope
- Removing the end date or the date-based topic visibility filter in general.
- Changing the topic visibility rules in the backend (there are none; filtering happens client-side in `topic-store.ts`).
- The other topics-page improvements tracked in `specs/20261226_topics-page-improvements/` (column widths, resizable columns, invoice checkmark).