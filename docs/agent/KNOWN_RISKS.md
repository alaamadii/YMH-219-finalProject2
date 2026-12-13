# Known risks and limits

- DevExpress authorization prevents UI implementation and full desktop demonstration. No WinForms shell, installer or real screenshots exist.
- SQLite data and backup files are not encrypted by default. Project isolation is enforced by application/database relationships, not by multi-user OS authorization.
- Windows ACL behavior and Visual Studio 2026 IDE operation require manual checks on a suitable Windows machine and user account.
- Secret-risk scanning of prompts and exported content is conservative and cannot prove that all sensitive text is absent. User preview/consent UI is pending.
- Optional OpenAI behavior is covered with fake HTTP and credential adapters; no real API call or key is authorized for this cycle.
- Backup/restore now rejects incomplete WAL checkpoints and foreign-key violations; destination moves do not overwrite another writer's file. These paths have real SQLite regressions, but power loss and all filesystem failure modes cannot be simulated here.
- Visual Studio 2026 IDE operation was not run; .NET SDK 10.0.402 Release CLI build passed. No real OpenAI request was made.
