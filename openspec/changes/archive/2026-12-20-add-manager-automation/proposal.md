# Proposal: add-manager-automation

## Why
Phase 4 of the YAAR Manager (roadmap 11d). Reviews should happen without a click: on a schedule, and when new pull
requests appear while the manager runs. What may go out under the user's name is decided per pull request author
(decision 18), observe rules never comment by themselves (concept section 6), new pull requests are found by polling
(decision 22). Source: UI design board "Settings · Automation and posting" and the project document "YAAR – Fat Client
«YAAR Manager»", phase 4.

## What Changes
- **Posting per author** (application layer, `posting.json` next to the other files of `%LOCALAPPDATA%\yaar`): Allow,
  Ask or Block per pull request author plus "Everyone else" (default Ask), and when a comment last went out per author.
- **Automatic run** (application layer): all open pull requests of a project, unchanged ones skipped, a budget in USD
  per run (no new pull request once it is used up), then per finding: released + Allow → posted as with "Post"
  (refused when the pull request changed); released + Block → recorded as skipped; everything else, and every
  observe finding, waits in the queue. Decisions are stored like those of the queue (decision 53).
- **Scheduled run**: on weekdays at the given times through the Windows task scheduler, also when the manager is
  closed: `YaarManager.exe --run-scheduled` from the installation folder; a running manager takes the run over.
- **Polling**: every n minutes while the manager runs, the same automatic run (finds new and changed pull requests).
- **Usage statistics**: collected daily at a given time (as `yaar stats collect`).
- **Pause automation** in the tray menu and on the settings page; the tray shows "Stopped" while paused.
- **Notifications**: a tray notification after a run with new critical or major findings (on by default) and,
  optionally, when findings wait for a decision; a click opens the finding queue.
- Settings pages "Automation and posting" and "Notifications" as in the design. Docs: decision 54, manual.

## Capabilities

### New Capabilities
- `manager-automation`: posting per author, automatic run, schedule, polling, statistics, pause, notifications.

### Modified Capabilities
_None._ The command line keeps its behaviour.

## Impact
- Code: `src/Yaar.Application` (`PostingStore`, `AutomationService`), `src/Yaar.Manager.Core` (automation
  controller, settings pages, tray), `src/Yaar.Manager` (task scheduler, notifications, `--run-scheduled`).
- Tests: application end to end with a fake Azure DevOps and fake models; manager controller with a fake scheduler and
  a fake notifier.
