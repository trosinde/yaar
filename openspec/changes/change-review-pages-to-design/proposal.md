# Proposal: change-review-pages-to-design

## Why

Owner test of 19.12.2026: "Go through 15 findings" showed one finding at a time with the code and the comment as raw
text, "Last run" and "Full matrix" showed the console output, and the wiki page in the rule detail was raw Markdown.
The design board "PRDetail" had a list of all findings with the chosen one beside it, and "Overview" had real tables.
The list never made it into the spec of `add-manager-review`, and the check against the boards (task 2.3) was never
done. Concept: "YADE Manager – Findings-Ansicht und «Last run» nach Design".

## What Changes

- **Findings**: list of all findings left (severity, rule, level, pull request, file and line, state), the chosen one
  right with "‹ Previous" / "Next ›", keys J / K and ↓ / ↑; P / F / S decide as before and the list shows the decision.
  Message and fix rendered as Markdown, code with syntax colours, line numbers and the finding's line marked, the
  comment rendered with its Markdown source below.
- **Last run**: the overview as rendered Markdown tables, generated once in the core (`OverviewMarkdown`); "Open as page"
  is gone in the manager (owner decision); the command line keeps its page.
- **Rule detail**: sections, rule text and wiki page rendered; the rule file as code under "Markdown source".
- Components: `MarkdownView` (Markdig → WPF document, links only http/https, HTML not rendered) and `CodeView`
  (AvalonEdit, read-only). New packages: AvalonEdit (owner decision: with the dependency, for more functionality);
  Markdig, already pinned for the manual builder, now also in the manager.

## Impact

- Capability `manager-review-display` (new). Core `OverviewMarkdown`; manager views. Decision 63.
- Open: measurement table as a table (rule detail › Measurements), the Full matrix in one wide table instead of blocks,
  categories as tabs with a side panel as on the board.
