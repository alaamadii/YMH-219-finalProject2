# Decision log

1. **Preserve accepted ADRs.** ADR-0001 defines local-first SQLite and optional consented AI. ADR-0002 defines integer revisions and incremental migrations. This cycle adds no competing ADR.
2. **Branch from the merged baseline.** Fetched `origin/main` and created `feat/backend-completion-20261213` at PR #22 merge `ba30825`; the previous PR branch was left intact.
3. **Complete backend before presentation.** Development-phase integration and a full SQLite acceptance journey are authorized. DevExpress UI and shell are outside this cycle.
4. **Evidence-based academic materials.** Describe working backend and planned UI separately. Use placeholders for missing student information and screenshots; report only verified test and migration results.
5. **Require a phase snapshot for onboarding v3.** A missing snapshot could silently export Unknown for a project in Design or later. The builder now fails fast; callers must load the selected project's phase explicitly.
6. **Fail closed on SQLite recovery.** Restore checks WAL checkpoint results and foreign-key integrity before replacement. Backup creation uses a temporary file and no-overwrite move so a concurrent writer's destination is preserved. Real SQLite regressions cover these cases.
