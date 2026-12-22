# Change: sharpen-rule-writing

## Why

The best practices for rules say: a rule is for judgement, and the model only decides what it sees. The skills, the rule
template and the built-in prompts did not know this. The template limited every rule to the changed lines and had no `Context`;
nobody asked whether an analyzer fits better; "Improve" changed the wording even when the model never got the file it needed.

## What Changes

- Skills `yaar-new-rule` and `yaar-rule-discovery` say unasked when an analyzer, an architecture test or a scanner fits better,
  and which one. The person decides.
- They determine what the model has to see and extend it in a fixed order. `yaar-new-rule` looks for an overlapping rule first.
- The rule template has `Context` and hints for `applies_to`, reading files and `Fail when`.
- "Find candidates" marks problems another tool finds exactly; they are not ticked. Drafts may have a `Context`.
- "Improve" (skill and built-in) first asks whether the model sees what it needs; it may add to `Context` and change `applies_to`.
- A rule that reads files outside `applies_to` needs a case from a pull request (`yaar-gym`, `yaar-examples`, `yaar-new-rule`).
- New skill `yaar-rule-check`: checks existing rules against the same list, as entry check (one rule, a category, all) and as final
  check that the other skills call after they wrote or changed a rule. A rule that fails goes back to draft, locally.
- `yaar gym release --status draft` takes an `observe` or `released` rule back to draft without a measurement.

## Impact

- Specs: rule-check (new), gym-release, rule-templates, rule-discovery, rule-improvement, gym-improve.
- Code: `RuleTemplates`, `CommentAnalysisService`, `RuleImproveService`, candidate lists of manager, YAAR Web and command line.
- Skills: seven of the twelve, and one new. Rules that exist do not change; the template is updated with "Update template".
- Decision 128.
