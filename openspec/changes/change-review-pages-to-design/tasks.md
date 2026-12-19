# Tasks: change-review-pages-to-design

- [x] 1.1 `OverviewMarkdown.Render` in the core. Verify: `OverviewMarkdownTests`.
- [x] 1.2 `MarkdownView` and `CodeView` (AvalonEdit). Verify: CI build; owner: comment, wiki page and code look right in light and dark theme.
- [x] 1.3 Findings list with Previous / Next and keys. Verify: `ReviewPagesTests` still green; owner against the board "PRDetail" with a screenshot in the pull request.
- [x] 1.4 Last run as tables, "Open as page" removed. Verify: owner against the board "Overview".
- [x] 1.5 Rule detail: sections, rule text, wiki page rendered. Verify: owner.
- [x] 1.6 Measurements as a table; Full matrix in one wide table; category tabs and side panel of the board. Core `ReviewOverview.Build(wide: true)` names rule and pull request of each cell; manager `GridTable` (frozen leading columns), tabs, cell click lists the findings. Verify: `ReviewOverviewTests.Wide_view_keeps_every_category_in_one_matrix_with_rule_and_pull_request_ids`, `ReviewPagesTests` (tab, cell, full matrix); owner against the board "Overview".
