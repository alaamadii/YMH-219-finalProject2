# Release-readiness checklist

The standard WinForms desktop app passed 185/185 Release tests and its win-x64 executable opened and closed locally. The installed DevExpress 26.1.7 Universal Trial remains insufficient for creating a DevExpress application under official WinForms EULA §1.4; the academic DevExpress criterion is unresolved. The older backend items below preserve historical evidence. Manual F01-F11, screenshots, accessibility/DPI, and clean-machine installation remain release checks.

## Verified backend

- [x] Release build succeeds with zero warnings.
- [x] 172 automated tests pass locally.
- [x] Formatter and EF migration parity pass.
- [x] NuGet vulnerability audit reports no known vulnerable packages.
- [x] Real SQLite restart, migration, concurrency, isolation, backup/restore, import, and provider-mock tests exist.
- [x] Dashboard backend benchmark is documented.

## Blocking before release

- [x] Verify installed DevExpress WinForms version (26.1.7) and `net10.0-windows` compatibility.
- [ ] Obtain an authorized full DevExpress licence or separate written authorization; support confirmed on 2026-12-11 that no free student licence is offered, and the installed Universal Trial EULA prohibits creating applications.
- [ ] Build the `net10.0-windows` executable and composition root.
- [ ] Implement loading/empty/error/conflict/consent/recovery states.
- [x] Implement non-destructive child-record archive/restore semantics.
- [x] Implement onboarding v2 tag transfer and safe v1 import compatibility.
- [ ] Complete keyboard, scaling, high-contrast, and screen-reader checks.
- [x] Run deterministic inaccessible-path, simulated disk-full/write-failure, interrupted-restore, rollback, and cleanup tests.
- [ ] Run manual Windows ACL/permission and clean-machine tests.
- [ ] Capture genuine product screenshots.
- [ ] Complete every F01–F11 manual journey and attach evidence.
- [ ] Choose and test packaging/installer strategy.
- [x] PR #18 merged as `c8e26950f296bb8d23733d23af73df91e649dc2f`.
- [x] PR #19 recovery-hardening merged as `bba3485e76418be55c25a01c4f1c768ed2ecad5b`.
- [x] PR #21 Phase 1 completion merged as `96e81c0059236d7e400ea156dc9ab91afb9c4218` after successful CI.
- [x] Merge the P2 development-phase persistence branch (PR #22, `ba30825`).

Unchecked items are release blockers, not optional polish.
## Desktop publish checkpoint (2026-12-13)

- [x] Build and test the standard WinForms desktop project in Release: 185/185 tests.
- [x] Publish a framework-dependent win-x64 directory and open/close `ProjectBrain.Desktop.exe` locally (exit code 0).
- [x] Keep DevExpress packages and license material out of the application and Git.
- [ ] Manually traverse F01-F11 dialogs, capture genuine screenshots, and check keyboard/high-DPI/screen-reader behavior.
- [ ] Verify clean-machine installation with the .NET 10 Windows Desktop Runtime and Windows ACL behavior.
- [ ] Resolve the university's DevExpress requirement; the standard WinForms application does not meet it.
