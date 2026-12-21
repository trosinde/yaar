## ADDED Requirements

### Requirement: One card per AI assistant
The YAAR Manager SHALL have a page "AI assistants" with one card each for Claude, GitHub Copilot and OpenCode, each with
a command-line and a desktop side showing whether the YAAR skills are set up and in which version.

#### Scenario: Status of both sides
- **WHEN** the skills are set up for OpenCode but not for Claude Code
- **THEN** the OpenCode card shows "set up" with the version and the Claude card shows "not set up" on its CLI side

### Requirement: One-click setup and setup prompt
Each side SHALL offer one-click setup where the tool allows it, a command to copy and a setup prompt to paste into the
assistant. YAAR SHALL change only its own `yaar-*` skills and make a backup before it writes a configuration file.

#### Scenario: Other skills stay
- **WHEN** the person sets up the skills for Claude Code and Claude Code has other skills
- **THEN** only the `yaar-*` skills are added or replaced

### Requirement: No secrets in skills and prompts
Skills, commands and setup prompts SHALL hold no key, token or project name.

#### Scenario: Prompt can be passed on
- **WHEN** the person copies the setup prompt
- **THEN** it holds no key, token, URL of the person's servers or project name

### Requirement: Rule development from text stays in the assistants
New rules from free text or architecture documents SHALL be made with the skills in an AI assistant; YAAR Web SHALL NOT
offer it.

#### Scenario: Web points to the manager
- **WHEN** an admin looks for rule development from text in YAAR Web
- **THEN** the manual explains to use an AI assistant with the YAAR skills set up in the manager
