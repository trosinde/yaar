# Proposal: add-rule-examples

## Why
The owner wants a wiki page per rule with a good and a bad example. Today the examples exist only as test cases in
`evaluation/expected-findings.md`, and cases of real pull requests hold no code (decision 44).

## What Changes
- Optional section `## Examples` in a rule: `### Bad: …` and `### Good: …`, each file as a code block, copied from the
  first synthetic (dry-run) bad and good case with code. Not in the prompt; left out of the rule fingerprint.
- `yaar rules examples <root> [<rule-id>]` writes the section and lists rules without a synthetic bad or good case.
- `yaar gym release` writes the examples first; `released` is refused without both, the rule file is restored when the
  release fails. Demoting needs none.
- Skill `yaar-examples`: writes missing synthetic cases with the user (`yaar gym add-case`), measures again, writes the
  examples. `yaar-gym` mentions the step.
- Docs: decision 44, `docs/rules.md`, manual chapters 5, 7, 11.

## Impact
Released rules need a synthetic bad and good case. Measurements stay valid when only the examples change. A column in
`yaar rules list` was considered and left out: `yaar rules examples` lists what is missing.
