# Tasks: change-overview-by-category

- [x] 1.1 One table per category, narrow table above 8 rules, sorting, errors below the tables. Verify:
      `ReviewOverviewTests`.
- [x] 1.2 HTML page with links, findings on click, switches. Verify: `ReviewOverviewTests` (columns, links, encoding);
      page with 22 synthetic rules and 32 pull requests checked in a browser.
- [x] 1.3 `ReviewService.Overview` writes the page; link below the tables; `--open`. Verify: `ReviewCommandTests`.
- [x] 1.4 Skill, README, `docs/review.md`, manual chapters 8 and 11, decision 47. Verify: `ManualTests`, review.
- [ ] 2.1 The owner asks OpenCode "run the open pull requests of <project>, category <name>". Verify: the output starts
      with "Review overview", one table per category, the link or "open the overview" shows the page.
