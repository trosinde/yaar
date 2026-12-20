# opencode-settings Specification

## Purpose

How YAAR opens OpenCode: one form in the setup assistant and in the settings (decision 78). Introduced by `add-opencode-settings`.

## Requirements

### Requirement: OpenCode is configured in one form
The setup assistant and Settings › OpenCode SHALL show the same form: whether OpenCode and the YAAR skills are found, "Open with", the path, environment variables and "Open OpenCode". A value typed in one place SHALL be there in the other.

#### Scenario: Try it
- **WHEN** the user clicks "Open OpenCode"
- **THEN** OpenCode opens in the rule folder of the current project with a harmless prompt, or the form says why not

### Requirement: OpenCode opens with the prompt
"Improve in OpenCode", "Add cases" and "Find candidates in OpenCode" SHALL open OpenCode Desktop with a new session in the rule folder and the prompt filled in, and SHALL put the prompt on the clipboard as well. When OpenCode does not open, the page SHALL show the reason.

#### Scenario: Older OpenCode Desktop
- **WHEN** "OpenCode Desktop, only the folder (older versions)" is chosen
- **THEN** the link opens the folder only, and the message says to paste the prompt

#### Scenario: No program for the link
- **WHEN** Windows knows no program for the link
- **THEN** the page shows "OpenCode did not open: …" and the prompt stays on the clipboard

### Requirement: Environment variables for OpenCode
The form SHALL set and remove environment variables of the Windows user. It SHALL refuse variables of Windows and names of passwords or keys, SHALL ask before it replaces a variable that YAAR did not set or removes one, and SHALL store only the names in `manager.json`.

#### Scenario: Proxy
- **WHEN** the user sets `HTTPS_PROXY`
- **THEN** every OpenCode started afterwards gets it, and the form says to close OpenCode completely first

#### Scenario: Key
- **WHEN** the user enters `ANTHROPIC_API_KEY`
- **THEN** nothing is set and the form says why
