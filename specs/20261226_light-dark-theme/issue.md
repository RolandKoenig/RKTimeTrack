# Issue
TimeTrack currently follows the operating system's color scheme. Users should be able to choose a light or dark theme independently and switch back to following the system at any time.

## Acceptance criteria
- The menu bar offers a keyboard-accessible theme selector showing the current preference (System, Light or Dark) on both TimeTracking and Topics.
- System is the default and follows system changes immediately. Selecting Light or Dark overrides system changes until the user selects System again.
- Switching takes effect without reloading the page or losing unsaved edits. The browser remembers the preference across visits when local storage is available.
- Both themes keep navigation, forms, tables, dialogs, notifications and status indicators readable. Active, focused and selected elements remain distinguishable.