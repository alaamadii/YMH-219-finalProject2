# Release-readiness checklist

## Verified backend

- [x] Release build succeeds with zero warnings.
- [x] 120 automated tests pass locally.
- [x] Formatter and EF migration parity pass.
- [x] NuGet vulnerability audit reports no known vulnerable packages.
- [x] Real SQLite restart, migration, concurrency, isolation, backup/restore, import, and provider-mock tests exist.
- [x] Dashboard backend benchmark is documented.

## Blocking before release

- [ ] Verify DevExpress WinForms version and licence.
- [ ] Build the `net10.0-windows` executable and composition root.
- [ ] Implement loading/empty/error/conflict/consent/recovery states.
- [x] Implement non-destructive child-record archive/restore semantics.
- [x] Implement onboarding v2 tag transfer and safe v1 import compatibility.
- [ ] Complete keyboard, scaling, high-contrast, and screen-reader checks.
- [ ] Run permission, inaccessible path, disk-full, interrupted restore, and clean-machine tests.
- [ ] Capture genuine product screenshots.
- [ ] Complete every F01–F11 manual journey and attach evidence.
- [ ] Choose and test packaging/installer strategy.
- [ ] Review and merge the feature PR; record CI URLs and merged commit.

Unchecked items are release blockers, not optional polish.
