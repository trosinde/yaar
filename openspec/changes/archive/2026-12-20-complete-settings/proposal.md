# Proposal: complete-settings

## Why

Owner test of 19.12.2026: "Everything of a project must be set in the project settings, everything global in the
global settings – I do not want to edit configuration files." The project form had only name, repositories, branches
and folder; default model, gym models, wiki, release thresholds, statistics, levels and severities lived only in
`yaar.json`. Also: review comments had no wiki link although the wiki was published, OpenCode Desktop was still not
found and there was no way to name its path, and the reporting pages took dates as text and showed "with a review of
the group" without a group.

## What Changes

- **Project settings** (Settings › Projects › Edit): section "Rule repository settings" with every key of `yaar.json` –
  default model, gym models (ticked from the listed models, cheapest first), minimum bad and good cases, wiki folder
  and page address, thresholds for "ready for released" and "noisy", usage statistics, levels and severities with
  definitions and examples. Save checks the file with the same reader as every command, restores it on a problem,
  keeps keys the form does not show and commits `yaar.json` (push on the Rules page).
- **Wiki link**: the code wiki is also found when it publishes a parent folder (for example the whole repository); the
  page path then includes the folder. Findings reviewed before the link existed get it when they are shown and posted.
- **OpenCode**: Settings › Assistant takes a path to OpenCode when the search finds nothing (stored in the manager's
  settings, used first).
- **Reporting**: date pickers instead of text; the reviewer group is picked from the groups that voted; the share says
  "With a human review" when no group is set.

## Impact

- Capability `manager-settings` (new). Application `RuleConfigFile.Settings/Save`, `ReviewService.WikiLinks`,
  `AzureDevOps.CodeWikiAsync`, `AssistantService.OwnPath`, `CoverageReport.Groups`. Decision 62. Manual chapters 05, 06,
  10, 11.
