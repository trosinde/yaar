# Tasks: add-rule-usage-stats

## 1. Recording in the review

- [ ] 1.1 `Reviewer` keeps one entry per rule (outcome, findings, model, input/output tokens, cost); optional list in `ReviewResult` (D1). Verify: `ReviewerTests.Each_rule_has_an_outcome` (not-applicable without model call, checked, finding, error) and `ReviewStoreTests.Review_saved_before_this_change_still_loads`.
- [ ] 1.2 Usage record and outbox (`YADE_STATS`, D2): written by `review run` for several rules, not for `--rule`, not with `stats.enabled: false`; IO error is a warning. Verify: `StatsRecordTests.Review_writes_one_record_without_code_or_text`, `Single_rule_run_writes_no_record`, `Switched_off_in_yade_json`, `Outbox_not_writable_is_a_warning`.
- [ ] 1.3 `yade.json`: `stats.enabled`, `stats.minReviews` with defaults. Verify: `YadeConfigTests.Stats_settings_and_defaults`.

## 2. Collect

- [ ] 2.1 `yade stats collect [--project <name>]`: worktree of the cached rule repository, orphan branch `yade-stats` when missing, one commit, push, outbox emptied only after the push (D3, D4). Verify: `StatsCollectTests.Records_are_pushed_and_the_outbox_is_emptied`, `Branch_is_created_without_rule_files`, `Rule_branch_is_not_touched` (local bare repositories).
- [ ] 2.2 Idempotent and concurrent: record already on the branch is not stored again; rejected push → fetch, rebase, push (max. 3). Verify: `StatsCollectTests.Record_already_pushed_is_not_stored_twice`, `Concurrent_push_is_rebased_and_nothing_is_lost`.
- [ ] 2.3 Failure keeps the records: no access, no remote → message, exit code 1. Verify: `StatsCollectTests.Refused_push_keeps_the_outbox`, `Rule_folder_without_remote_is_named`.

## 3. Show

- [ ] 3.1 `yade stats show [--project] [--since] [--json]`: rows per rule in review, rules without records with 0, marks from `stats.minReviews`, removed rules summed (D5). Verify: `StatsShowTests.Never_applicable_is_marked`, `Checked_without_finding_is_marked`, `Too_few_reviews_no_mark`, `Since_filters_by_time`, `Json_has_one_object_per_rule`.

## 4. Docs

- [ ] 4.1 Manual (reviews chapter, reference, troubleshooting: push rights), `CommandLine.Usage`, decision 37, roadmap row. Verify: `ManualTests`, review in the pull request.

## 5. Owner check

- [ ] 5.1 The owner runs a few reviews, then `yade stats collect` from a scheduled task and `yade stats show`. Verify: records appear on `yade-stats` of the rule repository, the outbox is empty, the table lists every rule in review.
