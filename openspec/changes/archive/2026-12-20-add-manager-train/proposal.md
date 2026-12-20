# Proposal: add-manager-train

## Why
Phase 2 of the YAAR Manager. The owner moved training before review (18.12.2026): rules have to be measured and
released before reviews are worth running from the manager. Today training works only through the command line and
the skills. This change brings the rule list, a rule's detail, the gym with live measurements, the release and the
step to OpenCode for improving a rule into the manager, so a rule goes from untested to `observe` in a few clicks.
Source: UI design (artifact "YAAR Fat Client – durchgängiges UI-Design", boards "Work · Train · Rules", "Rule detail",
"Gym", "Improve") and the project document "YAAR – Fat Client «YAAR Manager»", phase "Train".

## What Changes
- **Rules** page: the table of `yaar rules list` with filters (all, in review, next step open; category, status,
  level), the state of the rule folder (branch, commit, local and server commits, errors), actions "Sync rules",
  "Validate", "Generate examples and wiki", "Measure untested", and one next-step button per row.
- **Rule detail**: header, status ladder, release and demote, tabs for overview, rule text, test cases, measurements,
  examples and wiki, history. "Try on a pull request" shows that it comes with the review phase.
- **Release** from the manager: level and severity proposal (model call), release as `observe` or `released` with
  the same checks as `yaar gym release`, local commit, push on request.
- **Gym** page: measurements running and of the last day, one live measurement with boxes per case and model, stop,
  and the three endings with their next step (release as observe, improve, measure again). "Measure untested" with
  one confirmation for all rules that have cases but no measurement.
- **Improve in OpenCode**: opens OpenCode in the rule folder (OpenCode Desktop by its project link, else `opencode` in
  a terminal) and puts the prompt for the skill on the clipboard; the same for "Add cases". Missing OpenCode leads to
  the download hint of phase 1.
- Additions to `Yaar.Application` and `Yaar.Core` for this (next action per rule, cancellable measurement, untested
  rules with the number of calls, rule detail, folder state, push, history, OpenCode start). Every step goes to the
  diagnostic log.
- Docs: decision 51 (training before review), roadmap order (11b train, 11c review), manual chapter of the manager.

## Capabilities

### New Capabilities
- `manager-train`: rules, rule detail, release, gym and improve in the manager.

### Modified Capabilities
_None._ The command line keeps its output; the manager shell of phase 1 only gets the pages filled.

## Impact
- Code: `src/Yaar.Manager.Core` (view models), `src/Yaar.Manager` (views), `src/Yaar.Application` (`ProjectService`,
  `GymService`, new `TrainService`, `AssistantService`), `src/Yaar.Core/RuleRepository.cs` (state, push, history).
- Tests: `Yaar.Manager.Tests`, `Yaar.Application.Tests`, `Yaar.Core.Tests`.
- No new dependencies. No project data: tests use the demo rules and temporary git repositories.
