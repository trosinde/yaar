# Tasks: add-setup-endpoint-check

- [x] 1.1 `ModelSettings.Normalize` (D1). Verify: `ModelAccessTests.Base_url_is_completed_to_the_openai_endpoint`.
- [x] 1.2 `ModelGateway.ProbeAsync` and the setup model check with plain reasons (D2). Verify: `SetupCommandTests` (bare host, one model fails, reconfiguring keeps prices, failures explained).
- [x] 1.3 Setup steps: key, endpoint, first project with the guided dialogue (D2). Verify: `SetupCommandTests` (first setup with project, skipped steps, second setup).
- [x] 1.4 `ModelSelection.Choose/Write`, `yade models select --project`, dialogue uses it (D3). Verify: `ProjectDialogTests.Gym_models_are_written_into_yade_json`, review.
- [x] 1.5 `docs/model-access.md`. Verify: review in the pull request.
- [ ] 2.1 The owner runs `yade setup` against the real endpoint. Verify: owner confirms the model check.
