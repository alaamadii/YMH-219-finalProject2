# Documentation and pull request standards

## Documentation policy
Documentation is mandatory in the same PR as behavior changes. A documentation-only PR may define a plan but must clearly label it as **proposed**, **approved requirement**, or **implemented and verified**. Avoid empty placeholder files and invented screenshots or benchmark numbers.

## Required PR description
1. **Purpose and scope** — user problem, included behavior and explicit exclusions.
2. **Design** — relevant modules, dependency direction, data flow and ADR link for material decisions.
3. **Security and privacy** — trust boundaries, input validation, sensitive data handling, network disclosure.
4. **Verification** — exact commands and results, CI link, test cases, manual acceptance steps.
5. **Documentation** — changed pages and diagrams; note if not applicable.
6. **Risks and follow-ups** — limitations, migrations, compatibility and deferred work.

## Code and evidence
- Use feature branches and reviewable PRs; the owner merges after review.
- Record what was actually run, never assert unexecuted tests passed.
- Architecture diagrams should be Mermaid where possible, committed alongside the design.
- Entity and database changes update domain model, ERD and migration notes.
- New external calls update integration contract and privacy data-flow documentation.
- New UI workflows update user guide and accessibility notes.
- Security-relevant changes update threat model and tests.
- Changes in project behavior update the acceptance matrix evidence record when verified.

## Release documentation
Before release, prepare getting-started instructions, troubleshooting, known limitations, backup and restore instructions, screenshots of the actual app, UML/ER diagrams, and a Turkish university report grounded in the implemented code.

## Review checklist
- [ ] Documentation reflects this PR's actual behavior
- [ ] No secrets, personal data or private project content in examples
- [ ] Tests and limitations are accurately reported
- [ ] No references to nonexistent features as implemented
- [ ] Links and diagrams resolve correctly
