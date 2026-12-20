# Proposal: change-docs-manager-first

## Why
With the YADE Manager merged (phases 1–5, automation, reporting, pipeline check), the README and the user manual still
start from the command line and the AI assistant; the manager is one chapter near the end, and there is not a single
picture. The owner wants the manager in front to lower the entry barrier, the command line kept but moved back, and
screenshots throughout the manual as in his MCP servers. The manual is for users; how YADE is built belongs one level
down in the technical documents.

## What Changes
- `README.md` in the layout of the MCP servers with pictures of the manager: hero picture, four "Why" sections with a
  picture each, get started with the setup, learn more, roadmap, project.
- User manual `docs/manual/` reordered around the manager, a picture of the real view in every chapter that has a
  view: overview, requirements, installation and first start, the window, projects, rules, gym and release, review,
  automation and posting, reports, models and costs, updates and troubleshooting, the command line and the AI
  assistant (new chapter: everything the manager does, as commands and skills), pipeline, reference.
- Internals (how a review is made, files, jobs, layers) move out of the manual into `docs/architecture.md`.
- Screenshots like the MCP servers: `tools/Screenshots` renders the real WPF views with synthetic demo data at twice
  the size; workflow `screenshots.yml` runs it on a Windows runner for pull requests that change the manager and
  uploads the pictures; started by hand with "commit" it also commits them to the branch.
- `docs/README.md`, `docs/development.md` (section Screenshots, workflow, layout).

## Impact
`README.md`, `docs/`, `tools/Screenshots/` (dev tool, not in `Yade.slnx`, not shipped),
`.github/workflows/screenshots.yml`. The release PDF is built from the same chapters, so it gets the pictures. No
product code changes.
