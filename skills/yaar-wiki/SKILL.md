---
name: yaar-wiki
description: Generate one Markdown wiki page per YAAR rule in the rule repository, for the Azure DevOps code wiki. Use when the user wants wiki pages for the rules, wants to update them after rule changes, or asks where review comments link to ("make the wiki pages", "update the rule wiki").
---

# YAAR wiki

The rule repository holds one page per rule in its wiki folder (`wiki/` unless `yaar.json` sets `wiki.folder`), plus
`README.md` with all rules (decision 45). The folder is published as a code wiki in Azure DevOps, so a merge updates the
wiki; there is no upload. Review comments link a rule's page through `wiki.pageUrl` in `yaar.json` (decision 46). Runs
the `yaar` command line. Pushes only with the user's yes, through `--publish` (decision 58).

## Steps

1. **Project.** If the user names no project, run `yaar projects` and ask which one.
2. **Examples first.** Pages show the rule's `## Examples`. If rules lack them, offer `yaar-examples` first.
3. **Generate.** `yaar rules wiki --project <name>`. Show its output unchanged: written, removed, unchanged pages.
4. **Look.** Show one written page (for example the first rule) so the user sees the result.
5. **Publish.** Only when the user says so: `yaar rules wiki --project <name> --publish`. It writes the examples first,
   commits the rule files whose examples changed, the wiki folder and `yaar.json` (decision 59), pushes the rule branch
   and sets `wiki.pageUrl` when it is missing. Show its output unchanged. Never commit or push with git yourself.

## First time in a rule repository

When `--publish` says the code wiki is missing, tell the user once:

1. In Azure DevOps: Overview → Wiki → Publish code as wiki, choose the rule repository, its branch and the wiki folder.
   Only the user does this; YAAR never creates a wiki.
2. Run `yaar rules wiki --project <name> --publish` again: it finds the wiki and writes `wiki.pageUrl`.
3. Ask the user to open one rule page from a review comment once. If the wiki lives elsewhere, pass
   `--page-url <address with {category} and {id}>` instead.

## Rules

- Never edit a generated page by hand; change the rule and generate again. Pages without the generator's first line
  are never touched; `yaar rules wiki` stops when such a page is in the way.
