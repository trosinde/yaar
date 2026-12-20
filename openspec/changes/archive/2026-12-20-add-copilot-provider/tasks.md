# Tasks: add-copilot-provider

- [x] 1.1 `IModelBackend`, gateway routing, `ModelCatalog.With`, settings flag (D1). Verify: `ModelAccessTests.Prefixed_model_goes_to_the_backend_and_others_to_the_endpoint`, `Catalog_with_backend_models_keeps_the_endpoint_models`, `Copilot_switch_is_read_from_the_settings`.
- [x] 1.2 `CopilotBackend` with restricted sessions (D2, D3). Verify: builds in CI; review of the session options in the pull request.
- [x] 1.3 `ModelAccess` in every command, `yaar models copilot on|off`. Verify: `ModelsCommandTests.Copilot_on_and_off_changes_only_that_setting`, existing command tests.
- [x] 1.4 Model names across providers (D5). Verify: `ModelAccessTests.Same_model_of_another_provider_is_found_by_name`.
- [x] 1.5 Setup model source, settings without endpoint (D6). Verify: `SetupCommandTests.Model_source_copilot_only_drops_the_endpoint_and_both_keeps_it`, `ModelAccessTests.Settings_without_endpoint_need_copilot`, existing setup tests.
- [x] 1.6 Docs, decisions 32 and 33, `CLAUDE.md`. Verify: review in the pull request.
- [ ] 2.1 The owner switches Copilot on, lists the models and measures a rule with a `copilot/…` model. Verify: owner sees results and no permission other than read_file was granted.
