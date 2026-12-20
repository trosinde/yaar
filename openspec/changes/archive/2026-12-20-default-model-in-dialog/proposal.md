# Proposal: default-model-in-dialog

## Why
PR #24 asks for `defaultModel` only when it is missing and rules cannot be loaded. The owner wants the default model to
be part of the normal flow: `yaar setup` and `yaar projects add/edit` show the current value like every other setting
and let him keep or change it.

## What Changes
- Project dialogue step 3 "Models": gym models, then the default model with the current one marked; Enter keeps it.
  The summary shows it; it is written with the project, not before.
- `yaar setup` shows the default model of every existing project (not the one just added in the same run) and lets the
  user keep or change it; it warns when rules cannot be loaded without one.
- `yaar projects show` lists the default model.

## Impact
`ModelSelection.cs` (replaces `EnsureDefaultModel`), `ProjectDialog.cs`, `ProjectsCommand.cs`, `SetupCommand.cs`,
`docs/review.md`, tests.
