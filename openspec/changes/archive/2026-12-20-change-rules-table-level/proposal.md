# Proposal: change-rules-table-level

## Why
Level (L1 mechanical to L4 systemic) and severity together classify a rule, but `yade rules list` shows only the
severity. The owner wants to see the level of every rule in the overview.

## What Changes
- `yade rules list` gets a column **Level** between **In review** and **Severity** (Markdown and console table).
- The level stays a required field of every rule (unchanged).
- Decision 41; manual chapter 5, README, skill `yade-rules`.

## Capabilities

### New Capabilities
- `rules-table`: columns of the rule overview of `yade rules list`.

### Modified Capabilities
None.

## Impact
`ProjectsCommand.ListRules`, `ProjectsCommandTests`, docs and skill named above.
