# Proposal: change-rules-table-level

## Why
Level (L1 mechanical to L4 systemic) and severity together classify a rule, but `yaar rules list` shows only the
severity. The owner wants to see the level of every rule in the overview.

## What Changes
- `yaar rules list` gets a column **Level** between **In review** and **Severity** (Markdown and console table).
- The level stays a required field of every rule (unchanged).
- Decision 41; manual chapter 5, README, skill `yaar-rules`.

## Capabilities

### New Capabilities
- `rules-table`: columns of the rule overview of `yaar rules list`.

### Modified Capabilities
None.

## Impact
`ProjectsCommand.ListRules`, `ProjectsCommandTests`, docs and skill named above.
