# Change: add-finding-groups

## Why

A review reports one cause many times: one name used in five places gives five findings, one unwanted dependency gives a finding per file, and two
rules report the same dependency each in their own words. The person decides five times and the author gets five comments for one correction
(owner, 2026-12-22). YAAR joins nothing today: every finding is stored, shown and posted alone.

The first idea was a sentence in each rule ("one finding per term"). That is the wrong place: the same sentence in every rule, every rule measured
again, and it never helps between two rules.

## What Changes

- After the review YAAR groups the findings of a pull request that have the same cause. The rules, their prompts and their measurements stay as they are.
- Two steps: first without a model what is certainly the same, then one small model call per pull request for the rest, also between rules.
- A group is shown, decided and posted as one finding with the list of its other places and rules. One comment instead of five.
- Every single finding stays stored. Statistics, precision and the gym count per rule as before.
- Reviews that are already there can be grouped with a button, without running the rules again.

## Impact

- Specs: new finding-groups; manager-review, web-client.
- Code: new `FindingGroupService` in `Yaar.Application`; `ReviewResult`, `ReviewService`, `FindingDecisions`, `Reviewer.Comment`, `AutomationService`, cost
  reports, finding queue of the manager, `Findings.razor`, `yaar review`.
- Setting `grouping` in `yaar.json`. Decision 135, roadmap 16u.
