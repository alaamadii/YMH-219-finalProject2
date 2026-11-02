# Documentation index

Documentation is a maintained part of the product, not a release-time afterthought.

## Product
- [Complete MVP delivery master plan](mvp-delivery-plan.md)
- [PR roadmap and delivery tracking](development/pr-roadmap.md)
- [Approved MVP scope and acceptance criteria](product-scope-v1.md)
- [Release acceptance matrix](acceptance-matrix.md)

## Engineering
- [Documentation and PR standards](development/documentation-standards.md)
- [Architecture decisions](architecture/decisions/README.md)
- [Local-first architecture decision](architecture/decisions/0001-local-first-mvp.md)
- [Security and privacy baseline](security/security-baseline.md)

## Existing foundation
- [Architecture foundation](architecture.md)

## Planned, not yet implemented
Domain model and UML, database ERD/schema/migrations, OpenAI integration contract, UI guide, backup/restore guide, final Turkish university report. Add these with the corresponding implementation PRs. Never document unimplemented functionality as shipped.

## Source of truth
Product scope states **requirements**. Implementation documentation must cite actual code paths, tests and observed behavior. If requirements and implementation differ, record the gap explicitly rather than silently changing either.
