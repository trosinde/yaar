# Design: add-assistant-setup

Model: page "MCP clients" of the AzDO MCP manager (`trosinde/azdo-mcp`, `docs/manual/05-mcp-clients.md`, spec
`client-setup`): one card per tool, CLI and desktop side with a status dot each, one-click setup, backup before any
write, setup prompt, test question.

## Where the skills go (to be checked against each tool's documentation when built)
- OpenCode and OpenCode Desktop: the skills folder OpenCode reads (today `%USERPROFILE%\.agents\skills`).
- Claude Code: the user skills folder of Claude Code.
- Claude Desktop: no skills folder of its own – the card offers the skills as a zip to add in Claude, or says it is not supported.
- Copilot CLI and VS Code: the instructions or prompt files each reads; if a tool has no skills, the card says so and offers the setup prompt only.

## Rules
- YAAR changes only its own skill folders `yaar-*`; nothing else in a tool's configuration.
- A backup before writing any configuration file; "Not changed" with the reason if writing fails.
- No key, token or project name in any skill, command or prompt.
- Status reads the version from the skill files, so an outdated set shows "update".
