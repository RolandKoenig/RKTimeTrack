# Plan: Reorder topics on the Topics page

## Goal
Show the topics on the Topics page (`/topics`) in a fixed default order instead of the order of the source topics file:
1. Topics with `category == "Projekte"` come first, newest project first (by year, then number, both descending; e.g. `2026-0005`, `2026-0004`, ..., `2025-0012`, ...).
2. All other topics follow, sorted alphabetically by category, then by name.

## Decisions
- **Sort only for the Topics page, in the frontend.** The issue is about that page only. The topic store (`topic-store.ts`) also feeds the category and name dropdowns in `time-tracking-store.ts`, so the store and the API keep their current order. This leaves the day-entry editing views and their UI tests unchanged.
- **No API change.** `swagger.yaml` and `time-track-client.generated.ts` stay as they are.
- **Parse project names instead of comparing them as strings.** A name matching `^(\d{4})-(\d+)$` is split into year and number and compared numerically. That way `2026-004` and `2026-0005` still sort correctly even if the number of digits differs (the issue itself has `2026-004`).
- **Projects whose name does not match the pattern** stay inside the "Projekte" block, after the matching projects, in alphabetical order.
- **String comparison** uses `localeCompare` with `sensitivity: 'base'`, so case doesn't matter and German umlauts sort as expected.
- **Column sorting in the DataTable is turned off.** The `sortable` attribute is removed from the Category and Name columns, so the order described above is the only order on the page.

## Steps

### 1. Sorting in the Topics page
All changes go into `src/RolandK.TimeTrack.Service/ClientApp/src/views/TopicOverviewPage.vue`, because the sorting is only used there. No new util file.
- In `<script setup>`, add:
  - `const PROJECT_CATEGORY = "Projekte";`
  - `function compareTopics(a: TimeTrackingTopic, b: TimeTrackingTopic): number`
    - The "Projekte" category comes before every other category.
    - Both are projects: compare by parsed year descending, then by number descending. A matching name comes before a non-matching one, and non-matching names are compared alphabetically.
    - Neither is a project: compare by category, then by name, both ascending.
  - `const sortedTopics = computed(() => [...topicStore.topics].sort(compareTopics));`. This sorts a copy and never changes the store's array.
- Bind `:value="sortedTopics"` on the `DataTable` in place of `topicStore.topics`.
- Remove the `sortable` attribute from the `category` and `name` columns, so clicking a header no longer sorts the table.

### 2. UI test (Playwright)
The sort function is not exported from the page, so a Playwright test covers it instead of a Vitest unit test.
Add `src/RolandK.TimeTrack.Service.Tests/UiTests/TopicOverviewPageTests.cs`, following the pattern of `TimeTrackingPageTests.cs`:
- Mock `TopicRepositoryMock.GetAllTopicsAsync` to return a mixed, unsorted list:
  - `Projekte` entries from several years, e.g. `2025-0003`, `2026-0001`, `2026-0005`, `2026-004`
  - a `Projekte` entry whose name doesn't match the pattern
  - other categories and names in mixed order and case
- Open `/topics` and check the order of the Category and Name cells in the table rows:
  - Projects come first, newest first (`2026-0005`, `2026-004`, `2026-0001`, `2025-0003`), then the non-matching project.
  - The other topics follow, sorted by category, then by name.
- Click the Category header and check that the order of the rows stays the same.

### 3. Test data (optional)
Add a few `Projekte` entries in unsorted order (e.g. `2025-0003`, `2026-0001`, `2026-0005`) to `testdata/masterdata/topics.json`, so the sorting can be checked by hand during local development.

### 4. Verify
- `npm run build` (in `ClientApp`, for the type check)
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`

## Out of scope
- Changing the order in the category and name dropdowns of the day-entry editing views.
- Making the "Projekte" category name configurable.

## Note
The branch is named `feature/20261223_reorder-topics-colum` (no "n" at the end), but the spec folder is `specs/20261223_reorder-topics-column`. This plan is in the existing spec folder.
