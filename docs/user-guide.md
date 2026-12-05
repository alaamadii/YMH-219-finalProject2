# User guide status

The end-user DevExpress application is not yet available, so a screenshot-based user guide cannot truthfully be completed. This page records the intended journeys already supported by backend services and the exact remaining UI work.

## Implemented workflow contracts

1. Create, search, edit, archive, and restore isolated projects.
2. Create milestones and tasks; set priority, due date, milestone, status, blocker, and dependencies.
3. Keep Completed distinct from Verified; resolve blockers and explicitly reopen finished work.
4. Search project knowledge and decisions; add user-entered evidence references.
5. Read the offline dashboard, recent timeline, progress, blockers, and explainable next actions.
6. Generate and edit an offline prompt draft; optionally enhance an explicitly approved, secret-reviewed draft with OpenAI.
7. Generate a project brief; preview/sanitize an onboarding package and import it as a new project identity.
8. Create a validated backup and restore it with a pre-restore safety copy.

## Required UI states

Each future screen must show loading, empty, validation, conflict, cancellation, and recoverable-error states. Long database/file/network operations must be asynchronous. Evidence URLs and AI output are untrusted text and must never execute automatically.

## Screenshot rule

Only screenshots captured from the implemented DevExpress application may be added. Mockups, generated images, and screenshots from another tool must not be presented as product evidence.
