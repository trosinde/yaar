# Demo data

Synthetic only. `rules/` holds sample rules in the rule format (`rules/<category>/<name>.md`). Synthetic pull requests with planted
violations (the gym's baselines) follow with the first gym change.

`grouping/` holds findings and the groups they should give, with the answer of a stand-in for the model (`FindingGroupTests`, change
add-finding-groups).

`reference/` holds best practice rules and small pull requests that check in every build what the model gets to see
(`ReferenceContextTests`, decision 127).
