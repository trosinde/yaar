# Proposal: add-assistant-setup

**Status: planned** (owner, 2026-12-21).

## Why
Writing a new rule from free text or from architecture documents is a highly interactive process. It belongs in the
person's AI assistant – OpenCode, GitHub Copilot or Claude Code – with the YAAR skills, not in a web form. Today the
setup copies the skills to `%USERPROFILE%\.agents\skills` and only OpenCode is detected. The owner's MCP servers already
have a page "MCP clients" that connects every assistant with one click or a setup prompt; the YAAR Manager gets the same.

## What Changes
- A page "AI assistants" in the manager (Settings, and a link from Train): one card per tool, each with a command-line
  and a desktop side, like the MCP managers:

  | Tool | CLI | Desktop |
  |---|---|---|
  | Claude | Claude Code | Claude Desktop |
  | GitHub Copilot | Copilot CLI | VS Code |
  | OpenCode | OpenCode | OpenCode Desktop |

- Per side: status (skills set up, version of the skills, not set up), where the skills go, one-click "Set up", "Copy
  command" and a folded "Setup prompt" to paste into the assistant, then a test question ("Which YAAR skills do you
  know?").
- The skills stay those of the release (`skills/`): rule development from free text and architecture documents
  (`yaar-new-rule`), rule discovery, improving, gym, wiki and examples. An update of YAAR updates the skills where they
  were set up.
- YAAR Web gets no rule development from free text; it links to the manual.

## Not in this change
- MCP server of YAAR.
- New skills; only setting them up.

## Impact
- Capability `assistant-setup` (new). `AssistantService` and `InstallService` in `Yaar.Application`, new manager view,
  manual chapter, UI guideline section 7. Replaces the open part "free text and architecture docs" of roadmap row 7 for
  YAAR Web.
