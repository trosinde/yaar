# Proposal: change-endpoint-first

## Why
With both model sources on, YADE used GitHub Copilot for every model both offer (decision 33). The owner wants the
reverse: the API key endpoint is the normal way, the own Copilot license only steps in when the endpoint fails, for
example when the endpoint's budget is used up.

## What Changes
- Both sources on: a rule's model is resolved to the endpoint's model when the endpoint offers it, also for a rule
  released with `copilot/<id>`; Copilot models are used only for models the endpoint lacks.
- When an endpoint call fails (error status including a used-up budget, no network, time-out), the same model is asked
  once through GitHub Copilot. A wrong or invalid answer is not retried.
- `yade setup` describes source 3 as "both; the endpoint first, Copilot only when an endpoint call fails".
- Decision 38 replaces the Copilot preference of decision 33.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
None in `openspec/specs/`; the delta below adds the requirement to `model-access`.

## Impact
`ModelCatalog` (fallback instead of preferred provider), `ModelGateway` (fallback on endpoint failure, result names
the model that answered), `ModelAccess`, `SetupCommand`, docs (`model-access.md`, manual chapters 3 and 9), decision 38,
tests.
