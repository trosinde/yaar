# YAAR – instructions for coding agents

- Read `docs/konzept/yaar-konzept.md` and `docs/decisions.md` first; never ask again what `docs/decisions.md` decides.
  The concept is the source for every OpenSpec change. Order of changes: `docs/plan/roadmap.md`.
- Spec-driven with OpenSpec: no code without a change under `openspec/changes/`. Every task states how it is
  verified.
- Stack: .NET 10, C#, same settings as the owner's MCP servers (`Directory.Build.props`). The tray app comes last
  and follows the owner's MCP tray standard.
- Layers (decision 43): `Yaar.Core` domain, `Yaar.Application` workflows and wiring, clients (`Yaar.Cli`, later the
  tray) only input and output. New logic goes into a service of `Yaar.Application`, never into a client.
- Model access: one API key in the OpenAI format; models of several vendors behind it. Optionally the user's own
  GitHub Copilot license through the Copilot SDK (project `Yaar.Copilot`, models `copilot/<id>`, decision 32). Never a
  real key or token in the repo, in tests or in logs.
- No project data: only synthetic data under `demo/`. Never real repositories, URLs, code, review comments,
  people or rules.
- Everything in English: code, specs, UI strings, messages. The concept is in German.
- UI look is fixed (decision 65): every screen follows `docs/design/ui-guideline.md` ("Night Ops") with the tokens of
  `docs/design/tokens.json` – token brushes only, no colour literals or font names in views, sizes and radii from the
  scales, new screens listed in the guideline. `DesignGuidelineTests` checks every screen in every pull request; a red
  guideline test is fixed in the screen or by changing guideline and tokens together, never by loosening the test.
- Docs follow the change: a pull request that changes what users see (manager, command line, skills, pipeline template)
  updates `README.md` and the chapters of `docs/manual/` in the same pull request – the manual is for users, internals
  go to `docs/architecture.md`. Otherwise the task list of the OpenSpec change says `Docs: not affected – <reason>`.
  CI checks it (`build/check-docs.py`). Never commit screenshots by hand: the workflow "Screenshots" renders them after
  the merge and merges them itself.
- Repository settings and branch protection: `/setup-repository`, owner only, local session with `gh` admin rights.
