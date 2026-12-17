# Tasks: add-model-access

## 1. Settings and catalog

- [x] 1.1 `ModelSettings` (design D1). Verify: `ModelSettingsTests` (valid file, missing file, bad URL, negative price).
- [x] 1.2 `ModelCatalog` (design D2). Verify: `ModelCatalogTests` (price joined, no price, unknown model message).

## 2. Gateway

- [x] 2.1 `ModelGateway.Run` with forced JSON, fence removal, usage and cost (design D3). Verify: `ModelGatewayTests`
  (plain, fenced, no JSON, cost 0.006, no price, missing usage).
- [x] 2.2 Tool loop with `IReadTool` and round limit. Verify: `ModelGatewayTests` (tool call, round limit, unknown tool).
- [x] 2.3 `ApiKey` and error handling (design D4). Verify: `ModelGatewayTests` (missing key, 401; key in no message).

## 3. Command and documentation

- [x] 3.1 `yade models list [--models <file>]`. Verify: `ModelsCommandTests` (output lines quoted in the spec, exit codes).
- [x] 3.2 `docs/model-access.md` and `demo/models/models.json`. Verify: review in the pull request.

## 4. Open

- [x] 4.1 Windows credential store as a second key source (design D6) and `yade models key set|clear`. Verify:
  `ModelAccessTests.Windows_credential_store_round_trip` (runs on the Windows build), `ModelsCommandTests` (set, clear, errors).
- [ ] 4.2 The owner runs `yade models list` against the real endpoint locally. Verify: owner confirms the list matches
  the spike (no endpoint data is committed).
