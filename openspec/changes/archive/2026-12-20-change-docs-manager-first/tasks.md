# Tasks: change-docs-manager-first

## 1. Screenshots
- [x] 1.1 `tools/Screenshots`: renders the real views of the manager with synthetic data (git copy of `demo`, code repository with open and completed pull requests, in-memory Azure DevOps and models); measures, releases and reviews on the way. Verify: workflow "Screenshots" green; the owner looks at the pictures in the pull request.
- [x] 1.2 Workflow `screenshots.yml`: artifact on pull requests; by hand with "commit" also commits the pictures to the branch. Verify: the pictures of this pull request were committed by the workflow.

- [x] 1.3 CodeQL notes of the tool fixed: frozen pen for the frame, posted threads mapped with `Select`, no catch-all – a failed page ends the run with exit code 1 and the error. Verify: CodeQL check of this pull request without open notes; workflow "Screenshots" green.

## 2. Manual and README
- [x] 2.1 Manual reordered around the manager (15 chapters), a picture in every chapter about a page; command line and skills in chapter 13 with a table manager ↔ assistant ↔ command. Verify: `ManualTests` (links, index, commands); manual HTML artifact of the pull request.
- [x] 2.2 `README.md` in the layout of the MCP servers with hero and feature pictures. Verify: review in the pull request.
- [x] 2.3 Internals out of the manual into `docs/architecture.md`; `docs/README.md`, `docs/development.md` (screenshots, workflow, layout). Verify: review in the pull request.
- [ ] 2.4 The owner reads the manual (PDF of the next release) and sets YAAR up from chapter 3 alone. Verify: owner confirms.

## Verification notes
- The pictures show the real UI, including its limits: on 1280 px some table columns of the pages Rules and Rule
  effectiveness cut the rule id; emoji in comments render as monochrome circles in WPF.
