# P7 offline prompt generation

**Status:** Implemented and locally verified on `feat/complete-persistence-services`; PR/CI review and UI integration remain pending.

## Contract

`OfflinePromptGenerator` creates an editable Markdown draft for feature, bug-fix, refactor, or test work. The caller explicitly supplies one project, up to 50 selected project-owned tasks, up to 100 labeled context items, and optional additional instructions. Total selected input is limited to 60,000 characters.

The generated draft labels every task and context source, states the selected project and task status, includes type-specific implementation guidance, and tells the recipient not to invent execution or verification evidence. Identical input produces identical content. This generator itself has no HTTP client, API key, telemetry, persistence, or automatic execution; the separately documented P8 adapter can enhance a reviewed draft only after explicit approval.

## Secret-risk handling

Before rendering, local patterns conservatively scan for common OpenAI-style keys, GitHub tokens, AWS access keys, private-key headers, and credential assignments. Matches are replaced with `[REDACTED SECRET RISK]` and recorded as review findings without retaining the matched value in the draft.

This is defense in depth, not a guarantee. Absence of a finding does not prove content is safe, and human preview remains mandatory before copying, exporting, or later transmitting a prompt.

## Verification and limits

Tests cover deterministic rendering, source labels, every prompt type, project ownership, duplicate tasks, malformed context, aggregate input bounds, recognized-secret redaction, and explicit local-draft labeling. The full suite contains 90 passing tests locally on 2026-12-04.

Context assembly from repositories, draft persistence policy, and editor/copy UI remain separate work. The optional OpenAI provider core is now implemented separately, but its user approval UI remains blocked with the desktop shell. No F08 end-to-end acceptance is claimed.
