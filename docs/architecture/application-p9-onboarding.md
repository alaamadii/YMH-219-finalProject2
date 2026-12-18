# P9 project brief and onboarding package

**Status:** Core brief, schema-v2 tag transfer and schema-v1 compatibility merged previously. The current local feature branch adds phase-aware schema-v3 export/import. DevExpress UI remains pending.

## Project brief

`ProjectBriefGenerator` produces Markdown from one validated project package and deterministic next actions. It reports lifecycle, development phase, task totals, Completed and Verified separately, blockers, accepted/superseded decisions, recorded knowledge, setup instructions, and explained next actions. Missing sections remain explicitly unknown rather than inferred. The brief states that user-entered evidence and Verified status are not independent proof.

## Versioned package

Current schema version 3 contains exactly one project and its development phase plus milestones, tasks, dependency edges, knowledge, normalized knowledge tags, technical decisions, and evidence references. It deliberately has no settings, API credentials, logs, machine paths, activity history, or unrelated project records. Schema v1/v2 remain supported for safe legacy imports; missing phase maps to Unknown.

The export builder accepts explicit project-owned domain records and a required phase snapshot, validates all ownership and graph relationships, redacts recognized secret patterns in text, and returns the findings with a preview. Evidence URLs containing recognized secrets are rejected because redaction would invalidate or ambiguously alter the reference.

`JsonOnboardingPackageCodec` uses strict JSON with unknown members, comments, trailing commas, empty documents, reparse-point sources, non-JSON extensions, packages over 5 MiB, and output overwrite all rejected. Imported content is data only and is never executed.

## Import mapping

Every record is domain-validated before a database transaction begins. The importer rejects cross-project records, unknown dependency endpoints, cycles, invalid milestone/task/evidence links, invalid or duplicate tags, tag references outside packaged knowledge, schema confusion, and recognized unredacted secret risks. It creates a new project identity and new IDs for every child record, remaps milestone, dependency, evidence, and knowledge-tag relationships, then commits the entire graph atomically to the selected local workspace.

Original source IDs are never reused in the target workspace. Existing target projects remain untouched. Revisions restart at 1 while the validated recorded content, states, and UTC timestamps are preserved.

## Verification and limits

Real-SQLite round-trip tests cover preview redaction, strict v3 file write/read, knowledge-tag and phase remapping, safe v1/v2 import, new identity mapping, relationship preservation, existing-target isolation, no-overwrite behavior, unknown JSON fields, 5 MiB bounds, cross-project rejection, invalid-tag and secret-risk rejection before writes, and deterministic project-brief semantics. The full suite passed 180 tests locally on 2026-12-13.

The UI for selecting sections, previewing redactions, choosing files, confirming import, and resolving name conflicts remains pending. Pattern scanning is fallible and human preview is still required. No automatic repository files, credentials, personal settings, or external URL content are included.
