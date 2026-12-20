# Tasks: unify-finding-decisions

## 1. Application layer
- [x] 1.1 `FindingDecisions` with `ITriageStore`; `ReviewWorkflow.Decide` and `Findings` use it. Verify: `SharedTriageTests`, `ReviewWorkflowTests` and `AutomationServiceTests` pass unchanged.
- [x] 1.2 Findings known by place, also two at the same line; key for pages. Verify: `FindingDecisionsTests.A_review_that_runs_again_gives_new_numbers_and_the_decision_stays_at_its_finding`, `Two_findings_of_a_rule_at_the_same_place_are_decided_one_by_one`, `A_key_names_the_finding_whatever_its_number`.
- [x] 1.3 One decision at a time per pull request; somebody else's decision is not changed unseen. Verify: `FindingDecisionsTests.Two_people_who_post_at_the_same_moment_post_one_comment`, `A_decision_somebody_made_meanwhile_is_not_changed_unseen`.
- [x] 1.4 Nothing is posted without an answer about the comments; a comment at a neighbour does not count. Verify: `FindingDecisionsTests.Without_an_answer_about_the_comments_nothing_is_posted_and_nothing_withdrawn`, `A_comment_next_to_another_finding_does_not_stop_the_post`.

## 2. YAAR Web
- [x] 2.1 `DbTriageStore`; `ReviewBoard` and the page Findings decide through the workflow, with the key of the finding. Verify: end-to-end `ReviewTests` (post, wrong, change decision), `FindingDecisionsTests.The_web_workspace_counts_and_finds_decisions_by_place`.
- [x] 2.2 Database upgrade and places of old decisions. Verify: `SchemaUpgradeTests.Decisions_stored_by_number_get_the_place_of_their_finding`.

## 3. Command line
- [x] 3.1 `review apply` posts through the workflow, keeps the decision, takes `--reason`. Verify: `ReviewCommandTests.Apply_does_not_post_a_comment_again_and_keeps_the_decision_for_the_manager`, the existing `apply` tests unchanged.

## 4. Guard
- [x] 4.1 Architecture test for decisions in clients; infrastructure is also looked for in `.razor`. Verify: `ArchitectureTests.Clients_decide_findings_only_through_the_application_layer`.

## 5. Docs and plan
- [x] 5.1 Decision 97, roadmap row 13e, `docs/architecture.md`, `docs/review.md`, manual chapters 8, 13, 15 and 16. Verify: docs check in CI (`build/check-docs.py`).
