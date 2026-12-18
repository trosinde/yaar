# Proposal: add-manager-parallel

## Why
Owner question: where is the limit of parallel work set? Today it is fixed at 4 model calls at the same time (rules of
one pull request in a review, calls of a measurement); only the command line has `--parallel`. Pull requests are
reviewed one after the other. The owner wants it settable in the manager.

## What Changes
- Settings › Automation and posting: "Model calls at the same time" (1–16, default 4). It applies to reviews (by hand
  and automatic) and measurements in the gym; pull requests stay one after the other.
- Application layer: `ReviewWorkflow.Parallel` and `AutomationOptions.Parallel` pass the value to the review.

## Capabilities

### New Capabilities
- `manager-parallel`: the setting and its use in review and gym.

### Modified Capabilities
_None._

## Impact
- Code: `src/Yade.Application/ReviewWorkflow.cs`, `AutomationService.cs`, `src/Yade.Manager.Core` (settings, review
  session, gym), `src/Yade.Manager` (settings view).
- Tests: manager settings and the value reaching review and gym.
