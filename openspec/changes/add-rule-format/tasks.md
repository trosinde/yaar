# Tasks: add-rule-format

## 1. Format and schema

- [ ] 1.1 Add `schemas/rule.schema.json` (JSON Schema 2020-12) for the front matter. Verify: test validates all
  files under `demo/rules/` against the schema without errors.
- [ ] 1.2 Add demo rules under `demo/rules/` covering every field and every status, plus `demo/invalid-rules/`
  with one broken rule per error case. Verify: reviewed in the pull request; used by the tests below.

## 2. Loader in Yade.Core

- [ ] 2.1 Add `YamlDotNet` to `Directory.Packages.props` (approved by the owner, design D1). Verify: package
  pinned in `Directory.Packages.props`, SBOM lists it.
- [ ] 2.2 `Rule` record and `RuleLoader.Load(path)` returning rules and errors (design D2–D4). Verify: unit tests
  `RuleLoaderTests` for every scenario of spec `rule-format`.
- [ ] 2.3 `YadeConfig` reading `yade.json` with defaults (design D5). Verify: unit tests `YadeConfigTests`.

## 3. Command line

- [ ] 3.1 Project `src/Yade.Cli` with `yade rules validate <path>`; output one line per rule
  (`<name>  <status>  <level>  <model>`), then the errors, exit code 0/1. Verify: tests `RulesValidateTests`
  run the command on `demo/rules/` (exit 0) and `demo/invalid-rules/` (exit 1, every error listed).
- [ ] 3.2 Add `src/Yade.Cli` to `Yade.slnx` and `build/sbom.slnf`. Verify: CI green, SBOM lists YamlDotNet.

## 4. Documentation

- [ ] 4.1 `docs/rules.md` (English): every field, defaults, examples, how errors look. Verify: review in the pull
  request.
