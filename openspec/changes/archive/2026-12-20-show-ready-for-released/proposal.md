# Proposal: show-ready-for-released

## Why
"Ready for released" is shown only in Reporting › Rule effectiveness. To do lists every observe rule with "release when it held up",
ready or not, and Rules, Gym and the rule itself say nothing. The owner could not find the ready rules where rules are released
(owner test 20.12.2026). The concept wants the hint in To do too.

## What Changes
- To do: an observe rule says "ready for released · checked on 12 pull requests · precision 92 %" or what is missing; ready rules stand
  on top of the block Train. Observe rules that are not ready stay in the list and in the numbers, as before.
- Rules and Gym: "ready for released" in green below the status, the numbers in the tooltip.
- Rule detail: the same line as on To do.
- The numbers are those of the release question: all saved reviews, thresholds of `yaar.json`, with the decisions of the team when they
  are shared. The report keeps its period, so its numbers can differ.
- Still a hint, no gate: decisions 16 and 49 stay as they are. No new decision.

Not part of it: YAAR Web (it has no rule effectiveness yet) and `yaar rules list`.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-train`: readiness for released where rules are released.

## Impact
`ReportingService.Observed`, `ReviewSession`, the pages To do, Rules, Gym and rule detail, manual chapters 6, 7, 8 and 10.
