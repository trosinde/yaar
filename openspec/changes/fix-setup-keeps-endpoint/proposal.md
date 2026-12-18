# Proposal: fix-setup-keeps-endpoint

## Why
The owner chose model source 2 (GitHub Copilot) in `yade setup` while the gateway had hit its budget. Setup deleted
`baseUrl` from `models.json`, so the endpoint was gone: `yade models list` showed only `copilot/...` models, and going
back to the gateway needed the URL again. Switching the source must not lose settings.

## What Changes
- Source 2 keeps `baseUrl` and writes `"endpoint": { "enabled": false }`; setup says that the endpoint stays and that 3
  uses it again.
- Source 1 or 3 removes that flag, so the kept endpoint is used again without entering the URL.
- `ModelSettings` honours the flag only while Copilot is on; `yade models copilot off` removes it, so there is always a
  model source.

## Impact
`ModelSettings`, `SetupCommand.ModelSource`, `ModelsCommand` (copilot off), `docs/model-access.md`, manual chapter 9,
tests.
