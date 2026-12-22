# Proposal: add-list-folder

## Why
A rule can make the model read a file only when it knows the exact path. Design documents next to the code often have names that differ per
folder (`docs/design-<Name>.md`, `docs/api-<Name>.md`). The model cannot find them: it guesses, or the rule stays silent. The ways around it are
a list of file names under `Context`, which goes out of date, or an index file in every folder.

Owner request, 2026-12-22: the model shall be able to list the files of a folder. The concept already plans more read tools (section 3,
"im Repo suchen (offen)"); this is the small, bounded part of it.

## What Changes
- New read tool `list_folder(path)`: the names of the files and folders directly in one folder of the reviewed commit. Read only, inside the
  repository, not recursive, at most 200 entries.
- **Only rules that ask for it get it:** the tool is offered when the text of the rule names `list_folder`. For every other rule the prompt, the
  tools, the cost and the measurements stay exactly as they are.
- Review and gym, endpoint and GitHub Copilot behave the same.
- Skills, rule template, "Find candidates" and "Improve" no longer say that the model cannot list folders; they say when listing is the
  right way and what it costs.

## Impact
- Capabilities `model-access`, `local-review`, `reference-rules`, `rule-templates`.
- Code: `Yaar.Core` (`ListFolderTool`, `CommitFiles`, `CaseInput`, `RuleCall`, `GymMeasure`, `Reviewer`, `RuleTemplates`), `Yaar.Application`
  (`RuleImproveService`, `CommentAnalysisService`: prompt text only). `Yaar.Copilot` passes read tools through and needs no change.
- No screen, no setting, no new package, no new field in the rule format.
- A rule that names `list_folder` needs a YAAR version with this change on every computer and in the pipeline.
- Not part: searching file contents, recursive listing, finding callers. Such questions stay with an analyzer or an architecture test
  (decision 128).
