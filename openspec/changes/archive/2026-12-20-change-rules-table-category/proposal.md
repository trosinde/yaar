# Proposal: change-rules-table-category

## Why
In `yade rules list` the owner does not see the category of a rule (it only appears as a heading above each table),
and the column "Last measurement" (`2026-12-18: bad 1/1, good 2/2, proposal gpt-4.1-mini`) makes the table so wide
that it needs a very large screen.

## What Changes
- One table for all rules, sorted by category and id, with a column **Category** after **Rule** (Markdown and the
  framed console table). Replaces "one table per category" of decision 28.
- The column **Last measurement** becomes **Measured**: `2026-12-18 ✓ gpt-4.1-mini` when a model passed,
  `2026-12-18 ✗ bad 0/1, good 2/2` when none did, `-` when never measured.
- `--plain` lines name the category after the id.
- Decision 40; manual chapter 5, `docs/review.md`, README, skills `yade-rules` and `yade-gym-batch`.

## Capabilities

### New Capabilities
- `rules-overview`: the rule table of `yade rules list`.

### Modified Capabilities
None.

## Impact
`ProjectsCommand.ListRules`, `ProjectsCommandTests`, docs and skills named above.
