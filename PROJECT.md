# Project Brain Lite

Local-first .NET 10 project knowledge and developer onboarding application. Domain, Application, Infrastructure, and DevExpress WinForms 26.1.7 Desktop projects are organized as separate layers, with xUnit and real SQLite integration tests.

The current development cycle builds on merged PR #22 (`ba30825`) on `feat/backend-completion-20261213`. Backend integration, security verification, and the DevExpress WinForms desktop presentation are implemented locally. All nine desktop screens and dialogs now run on genuine DevExpress 26.1.7 controls (`XtraForm`, `XtraTabControl`, `GridControl`/`GridView`, `AccordionControl`, `BarManager` status bar, `SimpleButton`, `TextEdit`, `MemoEdit`, `ComboBoxEdit`, `ProgressBarControl`, `MarqueeProgressBarControl`, `SplitContainerControl`, `PanelControl`, `LabelControl`, `XtraMessageBox`, and DevExpress file/folder dialogs) behind the extensible `IUiControlFactory` and `UiTheme` design system (`WXI` vector skin with Dark/Light switching). Domain, Application, and Infrastructure remain free of UI and DevExpress references.

Release tests pass 189/189 (182 backend, 7 desktop including DevExpress control assertions and full 9-page + Dark/Light traversal); `dotnet format --verify-no-changes` and NuGet vulnerability audits pass with zero warnings; the Windows `win-x64` publish produces `ProjectBrain.Desktop.exe`. Eight forward migrations remain unchanged. Manual keyboard/high-DPI/clean-machine acceptance and student report cover details remain pending before final academic submission.

See [execution plan](docs/agent/EXECUTION_PLAN.md), [progress](docs/agent/PROGRESS.md), and [handoff](docs/agent/HANDOFF.md). Existing architecture, security, and product documents remain under `docs/`.
