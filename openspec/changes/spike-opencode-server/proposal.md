# Proposal: spike-opencode-server

## Why

Owner request of 19.12.2026: the gym card should have a prompt field that improves the rule with the installed YADE skills
in the manager itself. Today "Improve in OpenCode" opens another program and leaves the prompt on the clipboard; the manager
learns nothing about the result.

Two things must be known before that is built, and both were assumed wrongly so far:

- The idea of 19.12.2026 was written for the server of OpenCode 1. OpenCode 2 has another API and one background service per
  user instead of a server per program (design, "What the documentation says").
- OpenCode Desktop did not open from the manager. The change `add-opencode-settings` repairs that and makes opening, path and
  variables configurable in the setup assistant and the settings. The spike confirms it with the installed version and finds
  out which settings a server needs.

## What Changes

- A spike on the owner's computer: a throwaway console program in `spikes/opencode-server/` and a report
  `docs/spikes/opencode-server.md` that answers the ten questions there.
- **No product code.** Manager, command line and setup stay as they are.
- The report ends with go or no-go and the decision text for `docs/decisions.md`.

Expected after a go, as changes of their own: `add-opencode-server-settings` (the settings a server
needs, see design D5) and `add-gym-assistant` (prompt field, progress and questions on the gym card, measure again).

## Impact

- New capability `opencode-connection`. No screen changes in this spike.
- Docs: not affected – no product code.
