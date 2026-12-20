# Proposal: add-rule-wiki

## Why
Each rule needs a readable page the review comments can link to (decision 45). Generating and uploading in separate
steps would add dependencies; a code wiki needs no upload.

## What Changes
- `yade.json` key `wiki`: `folder` (default `wiki`) and `pageUrl` with `{id}` and `{category}`.
- `yade rules wiki <root>` writes `<folder>/<category>/<id>.md` per rule (not deprecated) and `<folder>/README.md`;
  removes generated pages of rules that are gone; never touches a page without the generator's marker.
- Skill `yade-wiki`: generates, shows, commits on request, and explains publishing the folder as a code wiki once.
- Docs: decision 45, `docs/rules.md`, manual chapters 5 and 11.

## Impact
No network access, no upload. The URL format of the Azure DevOps Server wiki is a template in `yade.json`, not code.
