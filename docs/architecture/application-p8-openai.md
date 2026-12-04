# P8 optional OpenAI prompt enhancement

**Status:** Provider core and protected credential storage are implemented and locally verified on `feat/complete-persistence-services`; editor/consent UI, PR/CI review, and live-account acceptance remain pending.

## Boundary and consent

`OpenAiPromptEnhancer` is an optional adapter behind `IAiPromptEnhancer`. Core prompt generation remains deterministic and offline. A caller must display the exact `PromptDraft`, obtain explicit approval, and pass `ContextApproved = true` for each request. A draft with any unresolved local secret-risk finding is rejected before the credential is read or HTTP is attempted.

Only the approved draft text, a fixed enhancement instruction, the selected model identifier, and an output-token bound are posted to `https://api.openai.com/v1/responses`. The request sets `store: false`, enables no tools, uploads no files, and sends no database identifiers. The adapter accepts only a completed response containing `output_text`; an incomplete or malformed response never replaces the local draft.

## Credential and network controls

`WindowsCredentialStore` stores the API key as a Generic credential named `ProjectBrainLite/OpenAI` in the current user's Windows Credential Manager vault. The key is read only after local validation and approval. It is not stored in SQLite, application settings, onboarding packages, logs, exception messages, or the JSON request body.

The adapter uses HTTPS, bearer authentication, a 30-second default timeout, cancellation, a maximum of three attempts, and retry delays capped at 10 seconds for HTTP 429 and server errors. Authentication, rate-limit, timeout, connectivity, provider, and invalid-response failures use typed safe errors which state that the original local draft was preserved. Provider response bodies are not copied into exceptions.

These choices follow the official [Responses API](https://developers.openai.com/api/reference/resources/responses/methods/create) and [API authentication guidance](https://developers.openai.com/api/reference/overview#authentication). `store: false` reduces provider-side application-state retention for this request but is not a promise that no operational data is processed; the UI must accurately disclose that approved content leaves the computer.

## Verification and residual work

Automated tests use a fake HTTP handler and fake credential store; they never call OpenAI or use a real key. They cover approved request shape and non-retention, success parsing, approval gating, secret-risk blocking, missing credentials, bounded retries, typed provider failures, and incomplete responses. The full suite contains 106 passing tests locally on 2026-12-04.

Remaining work is the DevExpress editor and context-selection UI, per-request disclosure/approval presentation, settings UI for saving/deleting the protected key, model-selection UX, live-account manual verification, and cost/usage disclosure. No F08 or F10 end-to-end acceptance is claimed.
