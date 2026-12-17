# Tasks: add-rule-format

## 1. Format and schema

- [x] 1.1 Add `schemas/rule.schema.json` (JSON Schema 2020-12) for the front matter. Verify: test validates all
  files under `demo/rules/` against the schema without errors.
- [x] 1.2 Demo rules under `demo/rules/<category>/` covering every field and every status, plus `demo/invalid/rules/`
  with one broken rule per error case. Verify: reviewed in the pull request; used by the tests below.

## 2. Loader in Yade.Core

- [ ] 2.1 Add `YamlDotNet` to `Directory.Packages.props` (approved by the owner, design D1). Verify: package
  pinned in `Directory.Packages.props`, SBOM lists it.
- [ ] 2.2 `Rule` record and `RuleLoader.Load(root)` returning rules and errors (design D2–D5). Verify: unit tests
  `RuleLoaderTests` for every scenario of spec `rule-format`.
- [ ] 2.3 `YadeConfig` reading `yade.json` with defaults (design D6). Verify: unit tests `YadeConfigTests`.

## 3. Command line

- [ ] 3.1 Project `src/Yade.Cli` with `yade rules validate <root>`; one line per rule
  (`<id>  <status>  <level>  <severity>  <model>`), then the errors, exit code 0/1. Verify: tests
  `RulesValidateTests` run the command on `demo` (exit 0) and `demo/invalid` (exit 1, every error listed).
- [ ] 3.2 Add `src/Yade.Cli` to `Yade.slnx` and `build/sbom.slnf`. Verify: CI green, SBOM lists YamlDotNet.

## 4. Documentation

- [ ] 4.1 `docs/rules.md` (English): every field and section, defaults, examples, how errors look. Verify: review
  in the pull request.
- [ ] 4.2 Verify against real rules: the owner runs `yade rules validate` on the rule repository locally; any
  deviation is fixed in the format or reported as a rule problem. Verify: exit code 0 or a list of findings the
  owner decides on (no rule content is committed here).
