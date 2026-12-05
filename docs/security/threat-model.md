# Threat model

## Scope and assumptions

Project Brain Lite is a single-user, local-first desktop MVP. It protects project boundaries inside the application but does not provide authorization against another Windows account or process that can read the user's files or memory. SQLite and backups are not encrypted by this product.

## Assets and boundaries

```mermaid
flowchart LR
  U[Local engineer] --> A[Desktop process]
  A --> D[(SQLite + WAL)]
  A --> B[Backup / onboarding files]
  A --> C[Windows Credential Manager]
  A -->|approved context| O[OpenAI API]
  X[Untrusted imports / URLs / AI text] --> A
```

Assets include project content, status/evidence truth, API credentials, backups, exports, and user consent. Trust boundaries are process-to-filesystem, process-to-Credential Manager, process-to-OpenAI, and imported/untrusted content entering the process.

## Primary threats and controls

| Threat | Current control | Residual risk |
| --- | --- | --- |
| Cross-project disclosure | Project ID required on stores, composite ownership FKs, isolation tests | Local DB reader bypasses application |
| Database corruption/migration loss | Integrity checks, transactions, WAL, operation lock, pre-migration backup | Disk/OS failure and untested disk-full paths |
| Stale overwrite | Positive revision concurrency tokens and explicit conflicts | User must resolve conflicts in future UI |
| Dependency cycles | Atomic recursive-CTE write and domain graph validation | Direct external DB modification |
| Secret in source/DB/export | Credential Manager, no credential schema fields, redaction and package validation | Pattern scanner cannot detect every secret |
| Unapproved AI disclosure | Explicit approval flag, secret-risk block, fixed HTTPS endpoint, bounded request, `store: false` | Approved text leaves the computer; provider processing still occurs |
| Malicious import | 5 MiB limit, strict JSON, unknown-field rejection, reparse-point rejection, invariant validation, new IDs, transaction | Social engineering in valid text remains possible |
| Unsafe URL/evidence | Only HTTP/HTTPS without embedded credentials; never fetched automatically | Target can later become malicious |
| False verification | Completed and Verified separate; evidence labeled as reference | User can enter inaccurate claims |
| Sensitive logs/errors | No full prompts/provider bodies/keys in errors; fixed activity summaries | Future UI/logging must preserve this rule |
| Backup theft | No overwrite, validation, documented sensitivity | Backups are plaintext |

## Release blockers

- DevExpress consent, recovery, conflict, and error screens are not implemented.
- Windows ACL/permission and disk-full fault testing is incomplete.
- Clean-machine packaging and installer behavior are unverified.
- Live OpenAI testing requires a user-managed key and must not expose it in test artifacts.
- Genuine accessibility and end-to-end UI acceptance remain pending.
