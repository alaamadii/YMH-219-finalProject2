# Release-readiness checklist

The installed DevExpress 26.1.7 Universal Trial is insufficient for creating this application under official WinForms EULA §1.4, despite the academic PDF's trial recommendation. An eligible development and distribution entitlement or written vendor clarification is required before the desktop work and release checks below. Package restore is not a license acceptance result. The 172-test item below is an older baseline; the latest verified backend cycle recorded 180/180 Release tests, with no desktop tests or screenshots.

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
