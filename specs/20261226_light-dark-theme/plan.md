# Plan: Support light and dark themes
## Goal
Let users control the frontend theme while keeping Bootstrap and PrimeVue in sync. Store the preference locally without API or account changes.

## Steps
1. Extend `ClientApp/src/util/color-mode-handling.ts` with a shared reactive preference and a single media query for `prefers-color-scheme: dark`. Resolve System from the query and listen for changes only when applying System. Re-evaluate the query immediately when returning to System.
2. Read and validate the preference from local storage before mounting Vue in `src/main.ts`. Default to System for missing, invalid or inaccessible values. Persist user changes and keep the in-memory selection usable if writes fail. Reuse `applyTheme` to update both `data-bs-theme` and `p-color-mode-dark` on the document root.
3. Add a labeled PrimeVue Select beside the status component in the Menubar end slot in `src/App.vue`. Bind it to the shared preference and check keyboard interaction and narrow layouts.
4. Review the active menu highlight and custom colors across TimeTracking, Topics and shared components. Replace fixed colors that lose contrast with Bootstrap variables or PrimeVue theme tokens. Check overlays and focus states in both modes.
5. Add Playwright tests under `RolandK.TimeTrack.Service.Tests/UiTests`. With fresh browser storage, emulate light and dark system changes, verify both root theme markers, then select an explicit override. Check that it survives system changes, navigation and reload. Switch back to System and verify immediate and subsequent updates. Cover switching during an unsaved edit.
6. Run the focused UI tests and the ClientApp production build. Manually check both pages, menus, dialogs and notifications in both themes at desktop and mobile widths.