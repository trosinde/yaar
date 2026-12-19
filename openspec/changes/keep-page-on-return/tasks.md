# Tasks: keep-page-on-return

- [x] 1.1 Projects updated in place, no change of project on return. Verify:
  `ReviewPagesTests.Coming_back_from_the_browser_keeps_the_finding_and_the_typed_comment`; CI job "Render screenshots (Windows)".
- [x] 1.2 Findings page fills the window, list and finding scroll on their own. Verify: CI job "Render screenshots (Windows)"
  chooses every finding and fails when the list moves.
- [ ] 1.3 A pressed mouse selects no further rows (implemented, check open). Verify: by hand on Windows – press a row, move over others, only the first is chosen.
- [x] 1.4 Docs: not affected – the manual describes both steps as they work now.
