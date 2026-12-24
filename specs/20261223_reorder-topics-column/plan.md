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
- **The column sorting in the DataTable stays.** The `sortable` columns on Category and Name keep working. The new order is only the initial order, when the user hasn't clicked a column header.

## Steps

### 1. Sort function (frontend util)
Create `src/RolandK.TimeTrack.Service/ClientApp/src/util/topic-sort-util.ts`:
- `export const PROJECT_CATEGORY = "Projekte";`
- `export function compareTopicsForOverview(a: TimeTrackingTopic, b: TimeTrackingTopic): number`
  - The "Projekte" category comes before every other category.
  - Both are projects: compare by parsed year descending, then by number descending. A matching name comes before a non-matching one, and non-matching names are compared alphabetically.
  - Neither is a project: compare by category, then by name, both ascending.
- `export function sortTopicsForOverview(topics: readonly TimeTrackingTopic[]): TimeTrackingTopic[]`: returns a sorted copy and never changes the store's array.

### 2. Use it in the Topics page
In `src/RolandK.TimeTrack.Service/ClientApp/src/views/TopicOverviewPage.vue`:
- Add `const sortedTopics = computed(() => sortTopicsForOverview(topicStore.topics));`
- Bind `:value="sortedTopics"` on the `DataTable` in place of `topicStore.topics`.

### 3. Frontend unit tests (Vitest)
Create `src/RolandK.TimeTrack.Service/ClientApp/src/util/__tests__/topic-sort-util.spec.ts`. These are the first Vitest tests in the repo, so check that `npm run test:unit -- --run` finds and runs them. The test cases:
- Projects come before all other categories, whatever order the input has.
- Projects are sorted newest first: same year with a higher number first, newer year first (`2026-0001` before `2025-0099`).
- Numbers with different digit counts sort numerically (`2026-0005` before `2026-004`).
- Project names that don't match the pattern go after the matching ones.
- Other topics are sorted by category, then by name, ignoring case.
- The input array is not changed.
- An empty list returns an empty list.

### 4. UI test (Playwright, optional but recommended)
Add `src/RolandK.TimeTrack.Service.Tests/UiTests/TopicOverviewPageTests.cs`, following the pattern of `TimeTrackingPageTests.cs`:
- Mock `TopicRepositoryMock.GetAllTopicsAsync` to return a mixed, unsorted list (a few `Projekte` entries and other categories).
- Open `/topics` and check the order of the Category and Name cells in the table rows.

### 5. Test data (optional)
Add a few `Projekte` entries in unsorted order (e.g. `2025-0003`, `2026-0001`, `2026-0005`) to `testdata/masterdata/topics.json`, so the sorting can be checked by hand during local development.

### 6. Verify
- `npm run test:unit -- --run` (in `ClientApp`)
- `npm run build` (in `ClientApp`, for the type check)
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`

## Out of scope
- Changing the order in the category and name dropdowns of the day-entry editing views.
- Making the "Projekte" category name configurable.

## Note
The branch is named `feature/20261223_reorder-topics-colum` (no "n" at the end), but the spec folder is `specs/20261223_reorder-topics-column`. This plan is in the existing spec folder.
