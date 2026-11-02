# ADR-0001: Local-first single-user MVP

**Status:** Accepted product direction
**Date:** 2026-11-02

## Context
Project Brain Lite is a university C# desktop application for engineers who manage several software projects. The primary workflows — status, tasks, decisions, memory and next actions — must remain useful without internet. Team collaboration is desired later but requires additional identity, authorization, hosting and synchronization work.

## Decision
- Build a Windows desktop application with .NET 10 and DevExpress WinForms.
- Persist core project data locally with SQLite and EF Core.
- Keep business rules independent of UI and persistence through Domain/Application/Infrastructure layering.
- Do not require an HTTP server, cloud account or online connection for core workflows.
- Treat OpenAI as an optional external enhancement with explicit user-approved context transmission.
- Export sanitized, project-specific onboarding packages for collaborators in the MVP; no live multi-user access.

## Alternatives considered
- Cloud-first shared service: easier multi-device collaboration but requires hosting, authentication, permissions and operational security immediately.
- AI-first project scanning on every launch: expensive, privacy-sensitive and may hallucinate project status.
- Single-file unstructured documentation: easy to start but weak for querying status, evidence and relationships.

## Consequences
- Offline reliability and reduced disclosure are prioritized.
- Cross-device live collaboration is deferred.
- SQLite is not automatically encrypted; secret storage and backup privacy require separate controls.
- The domain must model project ownership boundaries so future collaboration does not require wholesale data redesign.

## Verification
Offline user journeys, project isolation tests, SQLite persistence tests, and explicit network disclosure tests must be added with implementation PRs. This ADR records a decision, not a claim those tests exist.
