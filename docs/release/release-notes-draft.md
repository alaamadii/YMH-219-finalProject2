# Project Brain Lite MVP release notes (draft)

This is not a released desktop build. The merged backend contains a verified candidate with local-first project persistence, workspace/planning/knowledge services, dashboard, deterministic next actions, activity timeline, offline prompts, optional approved OpenAI enhancement, onboarding transfer, and backup/restore.

Local verification through 2026-12-12: Release build with zero warnings, 172 passing tests, formatter clean, EF model/migrations synchronized, and no vulnerable NuGet packages reported. Recovery tests cover inaccessible paths, simulated disk-full/write failures, interrupted initialization and replacement with rollback, artifact cleanup, serialization, retention, and migration failure. Development-phase tests cover restart persistence, concurrency, project write guards, activity transactions, schema constraints, and six-to-eight migration upgrade. The representative dashboard backend call measured 11.01 ms on the documented dataset.

Release blockers are authorization to develop with DevExpress (the installed Universal Trial EULA prohibits creating this application), the executable and composition root, user-facing workflows, genuine screenshots, clean-machine packaging, manual Windows ACL testing, and F01–F11 acceptance. Do not publish this draft as a completed MVP release.
