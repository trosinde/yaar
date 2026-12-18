# Tasks: add-copilot-provider

- [x] 1.1 `IModelBackend`, gateway routing, `ModelCatalog.With`, settings flag (D1). Verify: `ModelAccessTests.Prefixed_model_goes_to_the_backend_and_others_to_the_endpoint`, `Catalog_with_backend_models_keeps_the_endpoint_models`, `Copilot_switch_is_read_from_the_settings`.
- [x] 1.2 `CopilotBackend` with restricted sessions (D2, D3). Verify: builds in CI; review of the session options in the pull request.
- [x] 1.3 `ModelAccess` in every command, `yade models copilot on|off`. Verify: `ModelsCommandTests.Copilot_on_and_off_changes_only_that_setting`, existing command tests.
- [x] 1.4 Docs, decision 32, `CLAUDE.md`. Verify: review in the pull request.
- [ ] 2.1 The owner switches Copilot on, lists the models and measures a rule with a `copilot/…` model. Verify: owner sees results and no permission other than read_file was granted.
