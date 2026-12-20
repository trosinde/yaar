# Proposal: fix-gym-transport-errors

## Why
A measurement of the owner failed because the gateway's name could not be resolved (DNS) and connections broke. The
gym counted those runs as misses: the models "failed gate 1", and with "cheapest first" a model could even be stopped
early – although the rule was never checked. The stored message ("An error occurred while sending the request") did
not say why, so it was unclear whether the network or the rule was at fault.

## What Changes
- A call that cannot reach the model (transport error, time-out, error status of the endpoint, Copilot error) is
  retried twice when that may help (time-out, 408, 429, 5xx, connection lost); a wrong key or unknown model is not.
- After that the run is "not run" (`×`): neither hit nor miss, stored with `unavailable: true` and its full cause.
- A model with such runs is "incomplete": not proposed, not a ladder stop, release refused ("measurement incomplete").
- No early stop because of such runs; a model is stopped only when every run of a case could not reach it
  ("stopped: model not reachable").
- A wrong or invalid answer stays a miss of the model.
- Progress line, view, `gym show` and the manual show it.

## Impact
`ModelUnavailableException` (new), `ModelGateway.EndpointError`, `GymMeasure`, `GymReport`, `GymResults`, `GymRuns`,
`GymCommand`, `CopilotBackend.Plain`, `docs/gym.md`, manual chapters 7 and 10, decision 35, tests.
