# Plan: Highlight the active page in the menu

## Goal
Clearly indicate the current page in the menu bar, including on direct page loads and after navigation.

## Steps
1. Use Vue Router's exact active state to highlight the matching menu link and expose the current page to assistive technology.
2. Add a Playwright UI test covering direct loads and navigation between TimeTracking and Topics, including the inactive link.
3. Run the focused UI test and frontend build where the required tools are available.
