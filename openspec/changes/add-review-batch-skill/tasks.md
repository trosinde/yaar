# Tasks: add-review-batch-skill

- [ ] 1.1 `Reviewer.Select(rules, ruleId, set, category, status)`; `ReviewCommand` options `--category` and `--status`
      (observe | released), refused with `--rule` and for unknown values; message naming the filters when nothing
      matches; usage in `CommandLine.cs`. Verify: unit tests for category only, status only, both, with `--set`,
      refused with `--rule`, unknown category / status, nothing matches (no model call).
- [ ] 1.2 `yade review overview --pr <ids> [--all]`: compact view B by default, full matrix A with `--all`, both from
      the saved reviews as in `design.md` (symbols, traffic light, sorting, hits row, `ᵒ` for observe, `new` against
      the previous overview, "not reviewed", blocks of 8 rule columns), Markdown for agents and files, framed in a
      console. Verify: unit tests on saved review files incl. error and not reviewed; output matches `design.md`.
- [ ] 1.3 Skill `skills/yade-review-batch/SKILL.md`. Verify: `SetupCommandTests.Setup_installs_skills_and_writes_settings_and_project`
      (installed next to the other skills), review in the pull request.
- [ ] 1.4 `docs/review.md` (filters, `overview`), manual chapters 8 (new section "All open pull requests") and 11
      (skills table), roadmap note under 9. Verify: `ManualTests`, review in the pull request.
- [ ] 2.1 The owner asks OpenCode "run the open pull requests of <project>, category code, released only". Verify: one
      question at the start, one progress line per pull request, nothing posted, the matrix at the end, details only
      on request.
