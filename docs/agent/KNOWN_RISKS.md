# Known risks and limits

- DevExpress 26.1.7 Universal Trial is installed, but official WinForms EULA §1.4 prohibits creating applications/projects with the trial. This conflicts with the university PDF's trial recommendation. The user authorized a standard WinForms desktop path without DevExpress. That application can be functional, but it will not meet the university's mandatory DevExpress criterion. An eligible entitlement or written license clarification remains necessary for DevExpress integration. No license credentials or generated proprietary binaries belong in Git.
- SQLite data and backup files are not encrypted by default. Project isolation is enforced by application/database relationships, not by multi-user OS authorization.
- Windows ACL behavior and Visual Studio 2026 IDE operation require manual checks on a suitable Windows machine and user account.
- Secret-risk scanning of prompts and exported content is conservative and cannot prove that all sensitive text is absent. The UI must require explicit consent before any external AI request.
- Optional OpenAI behavior is covered with fake HTTP and credential adapters; no real API call or key is authorized for this cycle.
- Backup/restore now rejects incomplete WAL checkpoints and foreign-key violations; destination moves do not overwrite another writer's file. These paths have real SQLite regressions, but power loss and all filesystem failure modes cannot be simulated here.
- Visual Studio 2026 IDE operation was not run; .NET SDK 10.0.402 Release CLI build passed. No real OpenAI request was made.
- The WinForms message-loop test verified project switching and task isolation; it did not traverse every modal dialog. Manual F01-F11, keyboard, high-DPI, screen-reader, real screenshots, and clean-machine checks remain. The published executable requires the .NET 10 Windows Desktop Runtime.
