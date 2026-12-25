# Plan: Make the project category for sorting topics configurable

## Goal
The Topics page (`/topics`) puts topics of the category `Projekte` first (newest project first). This category name is hard coded in `TopicOverviewPage.vue`. It should come from an appsettings property instead:
- Property is set: topics of this category come first, sorted as today (year and number descending, non-matching names after them alphabetically). All other topics follow, sorted by category, then by name.
- Property is not set (missing, empty or whitespace): the project rule is ignored. All topics are sorted by category, then by name.

## Decisions
- **One appsettings section `UiOptions` for all UI options, with one sub-section per view.** There may be options for other views in the future, so the Topics page option is nested under `TopicsPage`:
  ```json
  "UiOptions": {
    "TopicsPage": {
      "ProjectCategory": "Projects"
    }
  }
  ```
  A new option for another view gets its own sub-section (e.g. `UiOptions:TimeTrackingPage`), without a new endpoint or a new store.
- **The term in this repository is `Projects`.** The project language is English, so the configuration, the test data and the tests use `Projects` instead of `Projekte`. After this change, `Projekte` no longer appears in the code.
- **Not set in `appsettings.json`.** So the default is "rule ignored", as the issue asks. The value is set in `appsettings.Development.json` and in `compose/docker-compose.yml` (`UiOptions__TopicsPage__ProjectCategory`), so local development behaves as today.
  - Note: the production configuration is not part of this repository. `UiOptions__TopicsPage__ProjectCategory` has to be set there to the category used in the production topics file (e.g. `Projekte`), otherwise production loses the project rule after deployment.
- **The options classes live in the Service project** (`RolandK.TimeTrack.Service`), not in the Application project. They only control how the UI shows data; there is no domain logic or use case behind them. This follows how the Service already reads its own settings (e.g. `Startup`).
- **Sorting stays in the frontend.** The frontend needs the value, so the Service gets a new endpoint `GET /api/ui/options` that returns all UI options (`UiOptions { TopicsPage: { ProjectCategory: string? } }`). An empty or whitespace value is returned as `null`, so the frontend only has to check for `null`.
  - Alternatives that were rejected: sorting in the backend (`/api/ui/topics` also feeds the dropdowns of the day-entry editing views, which must keep their order) and putting the value into `index.html` (needs changes in the index file mapping/CSP middleware, more complicated than an endpoint).
- **The frontend gets its own store for UI options** (`ui-options-store.ts`). It holds the options of all views, so future views read their options from the same store.
- **Comparison of the category stays exact** (`===`), as it is today.
- **The project name pattern (`yyyy-nnnn`) stays hard coded.** The issue only asks for the category name.

## Steps

### 1. Backend: options and endpoint
- Add the options classes in `src/RolandK.TimeTrack.Service/Api/Ui/Options/`:
  - `UiOptions.cs` with `public UiTopicsPageOptions TopicsPage { get; set; } = new();`
  - `UiTopicsPageOptions.cs` with `public string? ProjectCategory { get; set; }` and an XML comment that explains the "not set" case.
- In `Program.cs`, bind the options like the adapters do: create a `UiOptions` instance, `builder.Configuration.Bind("UiOptions", options)`, register it with `builder.Services.AddSingleton(options)`. This happens before `customizeWebApplicationBuilder` is called, so tests can replace the instance.
- Add `src/RolandK.TimeTrack.Service/Api/Ui/UiOptionsApi.cs` with `GetUiOptions(UiOptions options)`. It returns `Results.Ok(...)` with a new `UiOptions` instance in which an empty or whitespace `ProjectCategory` is `null` (the registered instance is not changed). Add `ProducesResponseType` attributes like in `TopicApi.cs`.
- Map it in `EndpointRouteBuilderExtensions.MapWeekApi`: `MapGet("/api/ui/options", UiOptionsApi.GetUiOptions)` with `.AddNoStoreCacheHeader()` and `.WithName(RemoveAsyncFromMethodName(nameof(UiOptionsApi.GetUiOptions)))`.

### 2. Configuration and test data
- `appsettings.Development.json`: add `"UiOptions": { "TopicsPage": { "ProjectCategory": "Projects" } }`.
- `compose/docker-compose.yml`: add `UiOptions__TopicsPage__ProjectCategory: "Projects"` to `environment`.
- `appsettings.json`: no change (not set by default).
- `testdata/masterdata/topics.json`: rename the category of the three project entries from `Projekte` to `Projects`, so they match the development configuration.

### 3. Update the API client
- Add the path `/api/ui/options` (tag `UiOptionsApi`, operationId `GetUiOptions`) and the schemas `UiOptions` and `UiTopicsPageOptions` (`projectCategory`: string, nullable) to `ClientApp/swagger.yaml`. Take the YAML from the Swagger UI of the running service in Development (`/swagger`), so it matches what Swashbuckle generates.
- Run `swagger.generate.ps1` to regenerate `src/services/time-track-client.generated.ts`. Do not edit the generated file by hand.

### 4. Frontend
- Add `src/stores/ui-options-store.ts` (Pinia store, same pattern as `topic-store.ts`). It is not specific to the Topics page:
  - Loads `getUiOptions()` once and exposes `options` (a `UiOptions`, or `null` while loading) and `isLoaded`.
  - Views read their own sub-object, e.g. `uiOptionsStore.options?.topicsPage`.
- In `TopicOverviewPage.vue`:
  - Remove the constant `PROJECT_CATEGORY`.
  - Read the project category from the store: `const projectCategory = computed(() => uiOptionsStore.options?.topicsPage?.projectCategory ?? null);`
  - In `compareTopics`, treat a topic as a project only if `projectCategory.value` is not `null` and `a.category === projectCategory.value`. If it is `null`, no topic is a project, so the existing category/name sorting is used for all topics.
  - Show the `DataTable` only after the options are loaded (`v-if="topicStore.topics && uiOptionsStore.isLoaded"`), so the table does not first show the order without the project rule and then jump to the other order.

### 5. Tests
Playwright UI tests are preferred (see AGENTS.md); the API endpoint gets an integration test, because "empty string maps to null" is easier to check there.
- `WebHostServerFixture`:
  - Add `public UiOptions UiOptions { get; } = new();` and register it with `services.Replace(ServiceDescriptor.Singleton(UiOptions))`.
  - In `Reset()`, set `UiOptions.TopicsPage.ProjectCategory = null`, so every test starts with "not set".
  - Because the endpoint reads the singleton on each request, tests can change the value without restarting the host.
- `UiTests/TopicOverviewPageTests.cs`:
  - Rename the category `Projekte` to `Projects` in the mock data and in `EXPECTED_CATEGORIES`.
  - The two existing tests set `_server.UiOptions.TopicsPage.ProjectCategory = "Projects"` in Arrange. The expected order stays the same.
  - New test `Topics_are_ordered_by_category_and_name_when_no_project_category_is_configured`: same unsorted mock data, `ProjectCategory = null`. Expected order: `Allgemein/Besprechung`, `Allgemein/meeting`, `Intern/Ärger`, `Intern/Weiterbildung`, then the `Projects` entries sorted alphabetically by name (`2025-0003 …`, `2026-0001 …`, `2026-0005 …`, `2026-004`, `Sonstiges Projekt`).
  - New test `Topics_of_configured_project_category_are_ordered_first`: set `ProjectCategory` to a different category (e.g. `"Intern"`) and mock topics so that the order proves the configured value is used and `Projects` is no longer special.
- `IntegrationTests/UiOptionsApiTests.cs` (pattern of `TopicApiTests.cs`):
  - `ProjectCategory = "Projects"` → response `topicsPage.projectCategory == "Projects"`.
  - `ProjectCategory = null` and `ProjectCategory = "  "` → response `topicsPage.projectCategory == null`.
- If `SecurityHeaderTests` or other tests enumerate all `/api/ui` endpoints, add the new endpoint there.

### 6. Verify
- `npm run build` and `npm run test:unit` (in `ClientApp`)
- `dotnet build RolandK.TimeTrack.slnx`
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`

## Out of scope
- Making the project name pattern (`yyyy-nnnn`) configurable.
- Changing the order in the category and name dropdowns of the day-entry editing views.
- Supporting more than one project category.
- Options for other views (the structure allows them, but none are added now).
