# Design: add-assistant-setup

Model: page "MCP clients" of the AzDO MCP manager (`trosinde/azdo-mcp`, `docs/manual/05-mcp-clients.md`, spec
`client-setup`): one card per tool, CLI and desktop side with a status dot each, one-click setup, backup before any
write, setup prompt, test question.

## Where the skills go (checked against the tools' documentation, December 2026)
- OpenCode and OpenCode Desktop: `~/.agents/skills` (https://opencode.ai/docs/skills: also `~/.config/opencode/skills` and `~/.claude/skills`).
- Claude Code: `~/.claude/skills` (https://code.claude.com/docs/en/skills, personal skills).
- Claude Desktop: no skills folder of its own – the card saves one zip file per skill to add in Claude.
- Copilot CLI and VS Code: `~/.copilot/skills` (https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-skills, https://code.visualstudio.com/docs/agents/reference/agent-skills-reference); the Copilot CLI also reads `~/.agents/skills`.

## Rules
- YAAR changes only its own skill folders `yaar-*`; nothing else in a tool's configuration.
- No configuration file of a tool is written, so no backup is needed; "Not done" with the reason if writing fails.
- No key, token or project name in any skill, command or prompt.
- Status reads the version from the skill files, so an outdated set shows "update".
