# Proposal: rerun-missing-rules

## Why
YAAR decides per pull request whether something is to do: when the saved review is of the current commit, it is skipped as a whole. So today
- a rule that failed is never repeated, the pull request counts as reviewed;
- a new or changed rule never reaches the pull requests reviewed before;
- the only way out is to run every rule again and pay for all of them.

Owner decision 2026-12-22: one mechanism for all cases. A rerun runs only the rules that have no valid result for the commit – a failed rule, a
new rule and a changed rule are the same case. No separate feature for errors.

## What Changes
- Each rule in a saved review keeps the version of the rule it ran with.
- A run asks per rule instead of per pull request: is there a valid result for this commit and this version? Only the others run.
- The new results are merged into the saved review of the commit; findings and decisions of the other rules stay.
- A new commit runs all rules, as today.
- Automatic runs give up on a rule that failed three times at the same commit and version, so a broken rule does not cost money at every
  poll. A run started by hand tries it again.
- Costs and usage statistics count only the rules that really ran.

## Impact
- Capabilities: new `review-missing-rules`; `manager-review`, `web-client`, `rule-usage-stats` change.
- Code: `Yaar.Core` (`RuleRun`, `Reviewer`), `Yaar.Application` (`ReviewSchedule`, `ReviewService`, `ReviewWorkflow`, `AutomationService`,
  `ReportingService`, `ProjectWorkspace`), the texts of the existing check box in the manager, `yaar review run` (`--all`).
- No new page, button or dialog. Saved reviews stay readable.
- Implement after `fix-lost-rule-answers`: it records the tokens of failed rules, which D4 needs.
