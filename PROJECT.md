# Project Brain Lite

Local-first .NET 10 project knowledge and developer onboarding application. Domain, Application, Infrastructure, and standard WinForms Desktop projects are organized as separate layers, with xUnit and real SQLite integration tests.

The current development cycle starts from merged PR #22 (`ba30825`) on `feat/backend-completion-20261213`. Backend integration, security verification, and the standard WinForms desktop workflows are implemented locally. The Release suite passed 185 tests (180 backend, 5 desktop); the Windows publish produced an executable that opened and closed locally. Eight migrations remain. DevExpress integration remains blocked by licensing and is an unmet academic criterion.

Desktop completion checkpoint: the university PDF recommends a DevExpress 30-day trial, while official WinForms EULA §1.4 prohibits creating applications or projects with that trial. This desktop build has no DevExpress dependency. Manual screenshots, high-DPI/keyboard review, clean-machine install, and university acceptance of the standard WinForms substitution are pending. All original backend commits and `6af5434` are preserved.

Approved visual design checkpoint: all nine files in `docs/ui-design/` have been mapped to the eight existing desktop screens and six interaction/state flows. The implementation plan is `docs/agent/UI_DESIGN_PLAN.md`. The presentation now uses a native WinForms rail, centralized colors/typography, responsive page sections, and project-scoped service calls. Full visual and accessibility acceptance still requires interactive review and genuine screenshots.

See [execution plan](docs/agent/EXECUTION_PLAN.md), [progress](docs/agent/PROGRESS.md), and [handoff](docs/agent/HANDOFF.md). Existing architecture, security, and product documents remain under `docs/`.
