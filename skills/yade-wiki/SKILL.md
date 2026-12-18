---
name: yade-wiki
description: Generate one Markdown wiki page per YADE rule in the rule repository, for the Azure DevOps code wiki. Use when the user wants wiki pages for the rules, wants to update them after rule changes, or asks where review comments link to ("make the wiki pages", "update the rule wiki").
---

# YADE wiki

The rule repository holds one page per rule in its wiki folder (`wiki/` unless `yade.json` sets `wiki.folder`), plus
`README.md` with all rules (decision 45). The folder is published as a code wiki in Azure DevOps, so a merge updates the
wiki; there is no upload. Review comments link a rule's page through `wiki.pageUrl` in `yade.json` (decision 46). Runs
the `yade` command line. Never pushes.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one.
2. **Examples first.** Pages show the rule's `## Examples`. If rules lack them, offer `yade-examples` first.
3. **Generate.** `yade rules wiki --project <name>`. Show its output unchanged: written, removed, unchanged pages.
4. **Look.** Show one written page (for example the first rule) so the user sees the result.
5. **Commit.** Only when the user says so: `git add <wiki folder>` and commit in the rule repository with a message like
   `Wiki pages of the rules`. Never push; tell the user to push.

## First time in a rule repository

Tell the user once, and only if `yade.json` has no `wiki.pageUrl`:

1. In Azure DevOps: Overview → Wiki → Publish code as wiki, choose the rule repository, its branch and the wiki folder.
2. Open one rule page there and copy its address. Put it into `yade.json` as `wiki.pageUrl` with `{category}` and `{id}`
   in place of the folder and the rule id, e.g.
   `"wiki": { "pageUrl": "https://<server>/<collection>/<project>/_wiki/wikis/<wiki>/?pagePath=/{category}/{id}" }`.
   Check the address once in the browser with a real rule id.
3. From then on every review comment links the rule's page.

## Rules

- Never edit a generated page by hand; change the rule and generate again. Pages without the generator's first line
  are never touched; `yade rules wiki` stops when such a page is in the way.
