# Onboarding package format v3

Schema v3 is the current export format in the local backend feature branch. It retains the v2 project, milestone, task, dependency, knowledge, knowledge-tag, decision and evidence sections and adds `DevelopmentPhase` to the `Project` record. The phase is an integer enum: `0` Unknown, `1` Requirements, `2` Design, `3` Implementation, `4` Testing.

The export builder requires an explicit `ProjectDevelopmentPhaseState` for the selected project and rejects a missing or foreign-project snapshot. This prevents a changed phase from silently exporting as Unknown. The phase is validated with the rest of the package before import. A v3 import persists the supplied phase under a new project identity. Legacy v1/v2 imports map phase to Unknown.

The existing strict 5 MiB JSON limit, unknown-property rejection, graph/ownership validation, secret-risk scanning, reparse-point checks, no-overwrite file writes, and transactional new-identity import still apply. Exports omit API credentials, settings, activity history, unrelated projects and local machine paths. Human review remains necessary because secret-risk scanning is fallible.
