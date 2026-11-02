# Security and privacy baseline

**Status:** Requirements baseline; controls must be verified as implemented in future PRs.

## Assets and trust boundaries
- Local project records, decisions, evidence, personal settings and onboarding exports.
- OpenAI API credentials and selected project context.
- Untrusted project descriptions, imported packages, repository content, URLs and AI output.
- Trust boundary: local app ↔ file system; local app ↔ external OpenAI API; exported project package ↔ recipient.

## Baseline controls
1. **Project isolation:** every project-owned record, query, AI context and export must be scoped to a selected project. Test attempts to cross project boundaries.
2. **Secrets:** store credentials in Windows-protected secret storage, never plaintext SQLite, source code, logs, or exported packages. Avoid including secrets in exception messages.
3. **AI privacy:** preview and explicitly approve selected context before sending. Default to minimal data. Secret scanning is fallible; user review remains required. Do not upload project files automatically.
4. **Input and imports:** validate length, type and format; enforce bounded package sizes; reject traversal paths, unsafe destinations and unexpected file formats; do not execute imported content.
5. **Database:** use EF Core parameterization, foreign keys, transactions and recoverable migrations; validate backup consistency. Do not imply SQLite encryption by default.
6. **Network:** enforce HTTPS, timeouts, cancellation, bounded retries and safe error messages. Do not automatically follow arbitrary untrusted URLs without validation.
7. **Logs:** redact sensitive data and do not log full AI prompts by default.
8. **Dependencies:** review vulnerable packages and keep CI checks updated.

## MVP exclusions and residual risks
No cloud accounts, server-side permissions, or synchronization in MVP. Local project separation is an application invariant, **not** protection from another Windows user with access to the database file. Full at-rest database encryption is not included by default; Windows filesystem permissions and optional future encryption must be assessed. An onboarding export cannot guarantee all sensitive text is detected automatically.

## Future threat-model tasks
Document attacker capabilities, misuse cases, sensitive data flows, and mitigations when SQLite, import/export, OpenAI, and any future team feature are implemented. Attach actual test evidence to the acceptance matrix.
