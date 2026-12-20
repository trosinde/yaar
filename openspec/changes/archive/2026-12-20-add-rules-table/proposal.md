# Proposal: add-rules-table

## Why
Asked for "the active rules", the agent summarized the output of `yade rules list` in its own words, grouped like the
rule folders. The owner wants a fixed overview instead: which rules exist, which run in a review, their state and
quality, and a way to pick one from the list.

## What Changes
- `yade rules list <root> --table`: one Markdown table per category (folder below `rules/`), rows numbered across
  the whole list. Columns: #, Rule, Title, Status, In review, Severity, Cases bad / good, Last measurement, Next.
- "In review" uses only existing terms: yes when the rule is enabled and its status is observe or released.
- "Last measurement": date, bad cases hit and good cases clean for the proposed model (or the best model when none
  passed), and the proposal.
- `--active`: only rules in review. Unknown options are rejected.
- New skill `yade-rules` for "show the rules": runs the table and shows it unchanged, so the answer looks the same
  every time. Review and gym skills use the same table and let the user pick by number or id.

## Impact
`src/Yade.Cli/ProjectsCommand.cs`, `src/Yade.Cli/CommandLine.cs`, both skills, `docs/review.md`, tests. The plain
output without options stays as it is.
