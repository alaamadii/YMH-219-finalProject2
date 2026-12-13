# Project Brain Lite

Local-first .NET 10 backend for a planned DevExpress WinForms project knowledge and developer onboarding application. The backend is organized into Domain, Application, and Infrastructure projects, with xUnit and real SQLite integration tests.

The current development cycle starts from merged PR #22 (`ba30825`) on `feat/backend-completion-20261213`. Development-phase application integration, a full backend acceptance journey, security verification, and university materials are complete locally. The Release suite passes 180 tests with eight database migrations. The desktop UI, executable shell, packaging, and live UI acceptance remain blocked by DevExpress authorization.

Desktop completion checkpoint: the university PDF recommends a DevExpress 30-day trial, while official WinForms EULA §1.4 prohibits creating applications or projects with that trial. Installed package version 26.1.7 and package restoration do not establish development entitlement. M7-M16 remain pending an eligible license or written clarification; the 180-test backend baseline and four local commits are preserved.

See [execution plan](docs/agent/EXECUTION_PLAN.md), [progress](docs/agent/PROGRESS.md), and [handoff](docs/agent/HANDOFF.md). Existing architecture, security, and product documents remain under `docs/`.
