# Plan: Voice input for the 'Description' field

## Context
The user wants to dictate the description of a time tracking entry instead of typing it: a microphone button next to the Description textarea switches on the device's microphone, the user speaks, and the recognized text goes into `selectedEntry.description`.
Chosen approach: the **browser's Web Speech API** (`SpeechRecognition`). It is frontend only and needs no new port, adapter or API. Limits: Firefox does not support it, so the button is hidden there. In Chrome/Edge the audio is processed on Google/Microsoft servers, in Safari on Apple servers.

## Steps

1. **Spec**: write `specs/20261229_voice-input-description/issue.md` (and `plan.md`) on the branch `feature/20261229_voice-input-description`.

2. **Allow the microphone**: `src/RolandK.TimeTrack.Service/Security/Middlewares/SecurityHeaderMiddleware.cs:27`
   `microphone=()` → `microphone=(self)`. Without this change the browser blocks `getUserMedia`/SpeechRecognition. The CSP (`default-src 'self'`) needs no change.
   Update the assertion in `src/RolandK.TimeTrack.Service.Tests/IntegrationTests/SecurityHeaderTests.cs:172` to match.

3. **New component** `ClientApp/src/views/timetracking/DictateDescriptionButton.vue`, built like `SearchOldEntriesButton.vue` (it emits an event and the parent sets the value):
   - Use `useSpeechRecognition` from `@vueuse/core` (already a dependency), with `lang: navigator.language` (fallback 'en-US'), `continuous: true` and `interimResults: true`.
   - `isSupported === false` → do not render the button.
   - PrimeVue `Button`, icon toggles between microphone and stop, red/pulsing while `isListening`, `aria-label`/`title` "Dictate description".
   - Click → `start()` / `stop()`. On `isFinal`, emit `descriptionDictated(text)`.
   - Errors (`error` ref, e.g. `not-allowed`, `no-speech`) → show a short message.
   - On unmount, or when the selected entry changes → `stop()`.

4. **Hook it up** in `DayEntryEditView.vue` (around line 166): put the button in `editor-and-button-container` next to `SearchOldEntriesButton`. The handler **appends** the text to the existing description (with a space in between; if the field is empty, just set it). It writes to `timeTrackingStore.selectedEntry.description`, so the existing throttled saving to the backend applies automatically.
   Optional: show the interim result (`result` while `!isFinal`) in grey under the textarea.

## Verification
- `dotnet build RolandK.TimeTrack.slnx`, `npm run type-check` in ClientApp.
- Playwright UI test `UiTests/DayEntryEditView_DictateDescriptionTests.cs`: real speech cannot be automated, so add a fake `window.SpeechRecognition` through `page.AddInitScriptAsync`. Its `start()` fires an `onresult` with "Test text". Then click the button and assert that the textarea holds the text and that it was saved. Second test: no SpeechRecognition → the button is not visible.
- Integration test for the changed Permissions-Policy header.
- `dotnet test RolandK.TimeTrack.slnx --filter-not-trait "Category=NeedsDocker"`.
- By hand in Chrome/Edge (HTTPS or localhost is required for microphone access): allow the microphone, dictate and check the text.
