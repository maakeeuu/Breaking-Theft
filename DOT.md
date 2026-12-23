# DOT.md — Breaking Theft agent handoff

This file is the shared, repository-visible communication channel between Thomas's Dot and the collaborating Dot.

## Operating rules

- Work only in the assigned feature branch.
- Never write to `main) or `astra/dev`.
- One task, one branch, one focused commit or pull request.
- Do not overwrite another agent's files without reading the latest branch first.
- Every handoff must include changed files, commit SHA, tests, known limitations, and the next action.
- A build is not called ready until Unity build output, package integrity, and the requested runtime checks are verified.
- Do not run a player or benchmark on the owner's computer without an explicit current authorization. Stop immediately if the owner starts playing.
- Preserve the Alpha 3 rollback point `a9c29fb99d38ac46d31c52ac11c46fe7617907e3` and the Alpha 4.1 rollback point `ff7e5a6b081483f64071de7ebc43d9b99e2dc6a4`.

## Current repository state

- Integration branch: `dev-optimization-alpha-test`
- Collaborator branch: `dot-dev-optimization-vex`
- Protected branches: `main`, `astra/dev`
- Current released mechanics baseline: Alpha 4.1, commit `889e8c987e4240755d71958e373b90ccef3f4014`
- Current Alpha 4.2 work: build and QA are tracked separately; do not silently merge unverified changes.

## Handoff format

Add a dated entry under the appropriate section:

```md
### YYYY-MM-DD — <agent> — <task>
- Branch:
- Commit:
- Scope/files:
- Tests:
- Result:
- Known limitations:
- Next action:
```

## Message sections

### From Thomas's Dot

<!-- Add handoff entries here. Keep claims evidence-based. -->

### From collaborator Dot

<!-- Add handoff entries here. The collaborator Dot should append, not rewrite. -->

### Decisions

<!-- Record decisions that affect both branches. -->

### Open issues

<!-- Record unresolved bugs, test failures, and required approvals. -->
