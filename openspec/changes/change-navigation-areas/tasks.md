# Tasks: change-navigation-areas

## 1. Navigation
- [x] 1.1 Areas, lines between the blocks, side bar per area, none for To do (D1). Verify: `ShellTests.Activity_bar_shows_the_areas_of_the_design_in_order`, `Side_bar_shows_only_the_pages_of_the_area`.
- [x] 1.2 Last page per area, start page, older `manager.json` (D2). Verify: `ShellTests.Each_area_remembers_its_last_page_also_after_a_restart`, `Last_page_of_an_older_manager_json_still_counts`.
- [x] 1.3 Numbers (D3). Verify: `ShellTests.Numbers_of_the_navigation_come_from_what_the_pages_read`, `ReviewPagesTests.To_do_counts_the_findings_and_the_queue_posts_skips_and_ends`, `Review_run_brings_the_number_of_findings_without_opening_to_do`.

## 2. Window
- [x] 2.1 Activity bar with names, header, status bar with the branches (D4). Verify: pictures of the workflow "Screenshots" after the merge, looked at one by one (what was wrong: fix-before-release).
- [x] 2.2 To do with one block per area. Verify: `ReviewPagesTests.To_do_counts_the_findings_and_the_queue_posts_skips_and_ends` (links to the areas).
- [x] 2.3 UI guideline. Verify: `DesignGuidelineTests`.
- [ ] 2.4 Owner checks the window against the boards, at 960 × 600 and at 100 %, 125 % and 150 % scaling (D5). Verify: owner confirms.

## 3. Docs
- [x] 3.1 Decision 79, roadmap 11g, guideline, manual chapters 03, 04, 05, 06, 08, 10. Verify: `DesignGuidelineTests.Every_screen_is_listed_in_the_guideline`, `ManualTests`, docs check in CI.
