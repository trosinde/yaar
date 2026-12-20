# Proposal: change-model-access-optional

## Why

Owner request (20.12.2026): API key and GitHub Copilot sign-in are optional. Who has neither still uses YADE, and the
buttons for training are not there. Today the setup assistant does not go on without a model source, the tray shows an error,
and buttons that need a model are shown and fail after the click. This holds for the manager and for YADE Web.

## What Changes

- **One answer to "is there model access?"** in `Yade.Application`, used by manager, YADE Web and command line: an endpoint
  with a key, or GitHub Copilot switched on and signed in. An unreachable endpoint is an error, not "no access".
- **Setup**: fourth choice "None for now" on "Model source". The assistant goes on; "Models" and "Gym models" say "Needs model
  access" and are not required. The tray is ready instead of red.
- **Training buttons are gone without access**: "Measure", "Measure untested", "Measure again", "Improve in OpenCode",
  "Add cases", "Propose level and severity" and the page "New rules". They are hidden, not greyed out.
- **Review buttons that start a model are gone too**, because a review needs a model as well: "Run review now", "Review
  selected", "Start review", "Run again", the reviews of the quality report.
- **What stays**: rules with their details, examples and wiki, stored measurements, release from a stored measurement, demote,
  open pull requests, going through findings that exist, decisions, reports and costs.
- **One line says why**: "No model access: reviews and training are off." with "Set up model access".
- **Automation**: scheduled run, polling, webhook and schedule of YADE Web start no review without access. Usage statistics go on.
- **YADE Web**: the same per project; its access is the project's endpoint and API key (no Copilot, decision 81). The server
  refuses the action even when somebody sends the form by hand.
- **Command line**: commands that need a model stop before any other work and say how to set up access.

## Impact

- Capabilities `model-access`, `setup`, `manager-shell`, `manager-train`, `manager-review`, `manager-automation`, `web-client`
  (deltas). Code in `Yade.Core` (model settings), `Yade.Application`, `Yade.Manager.Core`, `Yade.Manager`, `Yade.Web`, `Yade.Cli`.
- Screens: boards "Setup", "Settings", "Rules", "Gym", "Review" of "4 · Night Ops · alle Screens" and the web boards. No new
  screen; the line uses the existing hint component (decision 65).
- Decision 87 (85 and 86 belong to `add-shared-triage`). Roadmap 11j. Manual chapters 2, 3, 6, 7, 8, 9, 11, 13 and 16.
- `models.json` may have both sources switched off. Existing files keep their meaning.
