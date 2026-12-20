# Proposal: chore-openspec-cleanup

## Why
About 90 changes stood in `openspec/changes/`, none archived, although their code is merged. Open and done work could no longer
be told apart, and the main specs held only two capabilities. Most open tasks were checks only the owner can do on Windows or in
the company network. Gap E of the reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- Every merged change is archived in the order it reached `main` (also the changes of wave 1 merged while this pull request was open); the main specs under `openspec/specs/` now hold all
  capabilities, each with a written purpose. `restyle-manager-night-ops` is archived without merging its spec, because its
  `ui-design` spec was written to the main specs directly; `change-navigation-areas` keeps the scenario "Settings" of the shell
  layout. `spike-opencode-server` stays open: it is not done.
- `docs/plan/owner-checks.md` lists every owner check that was still open (84) and the other open tasks with their state.
- `add-manager-shell`: tasks 1.2, 4.2, 6.1, 6.4 and 8.1 ticked after a look at the code; the manual checks are in the list.
- Roadmap rows in order. Requirement "Tray icon" of `manager-shell` split in two (text too long for `--strict`).

Docs: not affected – only planning documents and specs change, nothing users see.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `repository-setup`: new requirement "Merged changes are archived".

## Impact
`openspec/changes/`, `openspec/specs/`, `docs/plan/owner-checks.md`, `docs/plan/roadmap.md`. No code.
