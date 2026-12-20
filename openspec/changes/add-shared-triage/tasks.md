# Tasks: add-shared-triage

- [x] 1.1 `StatsBranch.Store` and `ReadFolder` for any folder of `yade-stats`; `Collect` and `Read` use them. Verify:
  `UsageStatsTests` and `ReviewWorkflowTests.Run_end_collects_into_yade_stats` unchanged green.
- [x] 1.2 `yade.json` key `triage` (`shared`, `lineTolerance`), read, written and checked. Verify:
  `SharedTriageTests.Triage_settings_are_read_and_written`.
- [x] 1.3 `TriageMatch`: nearest finding within the tolerance, YADE comments as posted, state with person and different
  decisions. Verify: `SharedTriageTests.A_decision_matches_the_nearest_finding_within_the_tolerance`,
  `State_shows_who_decided_and_different_decisions`, `A_yade_comment_counts_as_posted`.
- [x] 1.4 Signed-in person from `connectionData`, Windows user as fallback. Verify:
  `SharedTriageTests.A_decision_reaches_the_other_computer_with_the_name_of_who_decided`.
- [x] 1.5 `ReviewWorkflow`: decision local first, pushed in the background as `TriageRecord`; `Sync` pushes what is left
  and reads the team's decisions once a minute; `Findings` with states, `Queue` only open ones; rows count the team's
  decisions; no second post. Verify: `SharedTriageTests` (two computers, offline, switched off, already commented),
  `ReviewWorkflowTests`, `AutomationServiceTests`.
- [x] 1.6 Reports read the team's decisions and say so. Verify: `ReportingServiceTests`, `ReportingPagesTests`.
- [x] 1.7 Manager: findings page lists all findings, state with name and tooltip, note on the decided finding, note for
  decisions not shared yet; rule repository settings "Decisions on findings". Verify:
  `ReviewPagesTests.Findings_decided_before_are_marked_and_the_queue_starts_at_an_open_one`, `SetupAndSettingsTests`.
- [x] 1.7a Changing a decision: `Decide` on a decided finding withdraws the comment (`CloseThreadAsync`), takes back the test
  case (`case` in the record, `RulePublisher` deletions, `PublishService.DeletedFeedbackFiles`), needs a reason for someone
  else's; manager "Change decision" (C), editable reason, confirmation. Verify:
  `SharedTriageTests.Changing_a_posted_finding_withdraws_the_comment_and_needs_a_reason_for_someone_elses`,
  `Changing_a_wrong_finding_takes_the_test_case_back`, `ReviewPagesTests.Findings_decided_before_are_marked_and_the_queue_starts_at_an_open_one`.
- [x] 1.7b YADE Web the same: "Change decision" under a decided finding (`ReviewBoard.ChangeAsync`,
  `ProjectWorkspace.Withdraw` and `TakeBackCase`, column `FindingDecisions.TestCase` with schema upgrade), reason for
  someone else's, audit keeps the old decision. Verify: end-to-end `ReviewTests` (reviewer changes the admin's posted
  finding to skipped; without a reason nothing changes), `SchemaUpgradeTests`, `WebDesignTests`.
- [x] 1.8 UI guideline: no new screen; column State as template column with token styles. Verify: `DesignGuidelineTests`.
- [x] 1.9 Docs: manual chapters 05, 08, 10, 15, `docs/architecture.md`, concept, roadmap 11i, decision 85. Verify:
  `build/check-docs.py`.
- [ ] 1.10 Picture `finding.png` with a decision of someone else. Verify: picture after the merge.
- [ ] 1.11 Owner: two people go through the findings of one real pull request; check that the decisions of one show on the
  other's computer and how often the lines of the two reviews differ (tolerance 3 enough?).
