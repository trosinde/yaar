# Design: add-user-manual

## D1 Same form as the MCP servers
README, `docs/README.md`, `docs/manual/index.md` with chapters `NN-name.md`, `docs/development.md` and the manual
builder are taken from the owner's AzDO MCP server, so all his projects read the same way.

## D2 Written for users
Each chapter says what to type, shows what YADE prints (real output, placeholder data only) and what to do next.
Technical documents (`rules.md`, `gym.md`, `review.md`, `model-access.md`, `repo-cache.md`) stay as reference and are
linked from the manual.

## D3 Troubleshooting from the real messages
Chapter 10 lists the error messages of the code with cause and fix, grouped by setup, projects, gym and review, plus
"the assistant does not run yade" (PATH and restart).

## D4 PDF
`ManualBuilder` joins index and chapters into one HTML for A4; links between chapters become anchors, links to other
documents of `docs/` become their page on GitHub. `Build-Manual.ps1` prints it with headless Edge. Markdig is used only
by this build tool, which is not part of `Yade.slnx` and not shipped.

## D5 Kept consistent by tests
`ManualTests` (no extra package): every relative link in the manual, `README.md`, `docs/README.md` and
`docs/development.md` points to an existing file; `index.md` links every chapter; every `yade <command> <sub-command>`
in the manual exists in the usage of the command line.
