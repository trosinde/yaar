# Tasks: add-rule-usage-stats

## 1. Recording in the review

- [x] 1.1 `Reviewer` keeps one entry per rule (outcome, findings, model, input/output tokens, cost); optional list `Runs` in `ReviewResult` (D1). Verify: `ReviewerTests.Each_rule_has_an_outcome` (not-applicable without model call, checked, finding, error) and `ReviewerTests.Review_saved_before_this_change_still_loads`.
- [x] 1.2 Usage record and outbox (`YAAR_STATS`, `--stats`, D2): written by `review run` for several rules, not for `--rule`, not without a remote, not with `stats.enabled: false`; IO error is a warning. Verify: `UsageStatsTests.Record_holds_ids_and_counts_but_no_code_text_or_people`, `UsageStatsTests.Outbox_lists_records_oldest_first_and_reports_broken_files`, `ReviewCommandTests.Review_of_the_active_rules_records_usage_and_a_single_rule_does_not`, `ReviewCommandTests.Review_without_rule_remote_records_nothing`.
- [x] 1.3 `yaar.json`: `stats.enabled`, `stats.minReviews` with defaults. Verify: `YaarConfigTests.Stats_settings_and_defaults`.

## 2. Collect

- [x] 2.1 `yaar stats collect [<root>]` (`--project` works): own clone per rule repository, orphan branch `yaar-stats` when missing, one commit, push, outbox emptied only after the push (D3, D4). Verify: `UsageStatsTests.Records_go_to_a_branch_without_rule_files_and_the_rule_branch_stays`, `StatsCommandTests.Collect_moves_the_outbox_into_the_branch_and_show_counts_per_rule` (local bare repositories).
- [x] 2.2 Idempotent and concurrent: a record already on the branch is not stored again; a failed push starts again from the branch's new state (max. 3 attempts). Verify: `UsageStatsTests.Record_already_on_the_branch_is_not_stored_twice`, `UsageStatsTests.Rejected_push_is_retried_and_nothing_is_lost` (a pre-receive hook rejects once).
- [x] 2.3 Failure keeps the records: no access → message, exit code 1. Verify: `UsageStatsTests.Unreachable_repository_is_an_error_and_read_of_a_new_repository_is_empty`, `StatsCommandTests.Nothing_to_collect_and_unreachable_repository_keeps_the_records`.

## 3. Show

- [x] 3.1 `yaar stats show <root> [--since] [--json]`: rows per rule in review, rules without records with 0, records not collected yet counted, marks from `stats.minReviews`, removed rules summed (D5). Verify: `UsageStatsTests.Rule_that_never_applies_is_marked`, `UsageStatsTests.Too_few_reviews_have_no_mark_and_findings_are_counted`, `UsageStatsTests.Since_and_duplicates_and_removed_rules`, `StatsCommandTests.Show_json_has_one_object_per_rule_and_marks_from_min_reviews`, `StatsCommandTests.Show_needs_a_rule_folder_with_a_remote`.

## 4. Docs

- [x] 4.1 Manual (chapter 8 section 4, reference, troubleshooting), `CommandLine.Usage`, decision 37, roadmap row. Verify: `ManualTests`, review in the pull request.

## 5. Owner check

- [ ] 5.1 The owner runs a few reviews, then `yaar stats collect --project <name>` from a scheduled task and `yaar stats show --project <name>`. Verify: records appear on `yaar-stats` of the rule repository, the rule branch is unchanged, the outbox is empty, the table lists every rule in review.
