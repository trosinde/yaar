# Tasks: add-opencode-settings

- [x] 1.1 Links are not taken for folders. Verify: `SetupAndSettingsTests.A_link_is_never_taken_for_a_folder`.
- [x] 1.2 Ways to open OpenCode, prompt in the link, reason when it fails. Verify: `ManagerTrainTests.Opencode_is_opened_the_way_the_user_chose`,
  `SetupAndSettingsTests.Opencode_that_does_not_open_says_why`.
- [x] 1.3 Variables of the Windows user. Verify: `ManagerTrainTests.Only_harmless_variables_are_set`,
  `SetupAndSettingsTests.Variables_for_opencode_are_set_for_the_windows_user_and_removed_again`.
- [x] 1.4 One form in assistant and settings. Verify: `SetupAndSettingsTests.Opencode_is_configured_in_the_assistant_as_in_the_settings`;
  the screenshots tool opens the section in a real window.
- [x] 1.5 UI guideline. Verify: `DesignGuidelineTests`.
- [x] 1.6 Manual chapters 3, 6 and 12. Verify: `build/check-docs.py`.
- [ ] 1.7 Owner, on Windows: "Open OpenCode" opens OpenCode Desktop in the rule folder with the prompt. Verify: by hand, with Desktop
  closed and open; when nothing opens, the message and the other entry of "Open with".
