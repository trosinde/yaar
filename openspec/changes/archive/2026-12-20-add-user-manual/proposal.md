# Proposal: add-user-manual

## Why
The owner found the documentation too technical and of lower quality than his MCP servers (AzDO-mcp): a user without
experience could not set YAAR up from it. The docs were reference notes for developers, with no path from download to
a first review and no help when something goes wrong.

## What Changes
- `README.md` in the layout of the MCP servers: tagline, what it does, "Why" sections, before and after, four steps to
  get started, learn more, roadmap, project footer.
- User manual `docs/manual/`: title page and contents (`index.md`) and eleven chapters – overview, requirements,
  installation and setup step by step with the real questions, projects, rules, rule improvement, gym, review,
  models and costs, messages and troubleshooting (cause and fix per message), reference.
- `docs/README.md` (table of documents) and `docs/development.md` (build, tests, manual, release, layout, OpenSpec).
- `docs/guide.md` is replaced by the manual.
- Manual as PDF: `build/ManualBuilder` (Markdig, same tool as the MCP servers) and `build/Build-Manual.ps1`; CI builds
  the HTML for every pull request; the release attaches `Yaar-Manual-<version>.pdf` and puts it into the zip.
- Tests keep the manual consistent: links resolve, the index lists every chapter, every `yaar …` command exists.

## Impact
`README.md`, `docs/`, `build/ManualBuilder/`, `build/Build-Manual.ps1`, `Directory.Packages.props` (Markdig 1.6.0, build
tool only, not shipped), `ci.yml`, `release.yml`, `tests/Yaar.Cli.Tests/ManualTests.cs`. No product code changes.
