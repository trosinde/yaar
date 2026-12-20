# Tasks: add-copilot-sign-in

- [x] 1.1 `CopilotBackend.IsSignedInAsync`, `SignInAsync` (device flow). Verify: build; owner check 2.1 (the SDK cannot sign in on CI).
- [x] 1.2 Setup offers the sign-in; `yaar models copilot login`. Verify: `ModelsCommandTests.Copilot_login_needs_the_settings_file`, owner check 2.1.
- [x] 1.3 Manual, decision 36. Verify: `ManualTests`, review in the pull request.
- [ ] 2.1 The owner runs `yaar setup` with source 2 on a computer without Copilot sign-in. Verify: code and page shown, after confirming the Copilot models are listed; a second setup does not ask again.
