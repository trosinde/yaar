# Proposal: spike-opencode-server

## Why

Owner request of 19.12.2026: the gym card should have a prompt field that improves the rule with the installed YADE skills
in the manager itself. Today "Improve in OpenCode" opens another program and leaves the prompt on the clipboard; the manager
learns nothing about the result.

Two things must be known before that is built, and both were assumed wrongly so far:

- The idea of 19.12.2026 was written for the server of OpenCode 1. OpenCode 2 has another API and one background service per
  user instead of a server per program (design, "What the documentation says").
- OpenCode often does not open directly. The manager uses the link `opencode://open-project`, which OpenCode 2 Desktop seems
  not to handle any more; the owner could not find where to configure it either: an own path exists only in Settings ›
  OpenCode, not in the setup assistant.

## What Changes

- A spike on the owner's computer: a throwaway console program in `spikes/opencode-server/` and a report
  `docs/spikes/opencode-server.md` that answers the ten questions there.
- **No product code.** Manager, command line and setup stay as they are.
- The report ends with go or no-go and the decision text for `docs/decisions.md`.

Expected after a go, as changes of their own: `add-opencode-settings` (configure OpenCode in the setup assistant and the
settings, see design D5) and `add-gym-assistant` (prompt field, progress and questions on the gym card, measure again).

## Impact

- New capability `opencode-connection`. No screen changes in this spike.
- Docs: not affected – no product code.
