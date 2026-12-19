# Proposal: add-opencode-settings

## Why

Owner test of 19.12.2026, reported more than once: OpenCode Desktop does not open from the manager, and there is no visible place
to configure it.

- **Fault:** the manager took every target that does not start with "http" for a folder and tried to create it. For
  `opencode://…` that fails under Windows, and no message was shown. The prompt was on the clipboard, nothing else happened.
- The link only opened the folder; OpenCode 2 Desktop seems not to handle it any more. The newer link takes the prompt along.
- An own path existed only in Settings › OpenCode, not in the setup assistant; variables could not be set at all.

## What Changes

- Links are recognised as links. When OpenCode does not open, the page says why.
- One form in the setup assistant and the settings: "Open with", path, environment variables, and "Open OpenCode" to try it.
- OpenCode Desktop opens a new session with the prompt filled in; the older link can be chosen.
- Variables are set for the Windows user after a question when one exists already; passwords and keys are refused.

Not included: settings for an OpenCode server. Nothing would use them before the spike `spike-opencode-server` is done.

## Impact

- New capability `opencode-settings`. Application (`AssistantService`, `UserVariables`), manager core, `OpenCodeView`, `SettingsView`.
- Screen: board "Settings · OpenCode" and the last step of the board "Setup" of the design canvas; no new screen file.
- Docs: manual chapters 3, 6 and 12.
