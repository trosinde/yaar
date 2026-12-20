# Proposal: add-setup-endpoint-check

## Why

`yaar setup` should end with a working model connection, and the endpoint should be easy to enter. Pull request #15
did this together with its own project dialogue; the project part is replaced by `add-guided-project-setup`, the rest
is taken over here (owner, 2026-12-18).

## What Changes

- Model endpoint: the host alone is enough (`/v1` is added); a pasted `/anthropic`, `/v1/messages` or
  `/chat/completions` is reduced to `/v1`.
- `yaar setup` in five steps: skills, API key (stored encrypted), endpoint (re-runnable, keeps prices), model check
  (every model gets a tiny request: OK/FAIL with time and a plain reason for DNS, key or timeout problems), first
  project with the guided dialogue of `yaar projects add`, PATH.
- `yaar models select --project <name>`: numbered choice of the gym models, written to `gym.models`; the project
  dialogue uses the same choice.

## Impact

- Capabilities `model-access` and `release` (setup). `ModelGateway.ProbeAsync`, `ModelSettings.Normalize`.
