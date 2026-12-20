# Tasks: fix-web-rule-publish

## 1. Rule folder
- [x] 1.1 Update keeps local commits on top; published work is left out once it is on the branch. Verify: `WebRulePublishTests.A_release_that_waits_does_not_block_new_rules`, `A_pull_request_that_waits_is_not_opened_twice_and_later_work_stays`.
- [x] 1.2 A conflict changes nothing, names the files, and the branch can be taken. Verify: `WebRulePublishTests.A_conflict_changes_nothing_and_the_rule_branch_can_be_taken`.

## 2. Publish
- [x] 2.1 "Commit and push" through a pull request in Azure DevOps, through a push elsewhere. Verify: `WebRulePublishTests.In_azure_devops_the_changes_go_through_a_pull_request`, `Push_after_somebody_else_pushed_goes_through`, end-to-end `GymTests`.

## 3. Reviews and page
- [x] 3.1 A review during a conflict uses the rules the server has and says so. Verify: `WebRulePublishTests.Reviews_go_on_with_the_rules_of_the_server_during_a_conflict_and_say_so`.
- [x] 3.2 Page Train: text of the result, conflict card with "Take the rule branch". Verify: `WebDesignTests`, end-to-end `GymTests`.

## 4. Docs and plan
- [x] 4.1 Decision 98, roadmap row 13f, `docs/architecture.md`, manual chapter 16. Verify: docs check in CI (`build/check-docs.py`).
