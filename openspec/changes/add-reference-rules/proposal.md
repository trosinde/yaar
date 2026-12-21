# Proposal: add-reference-rules

## Why
A rule can only judge what the model gets. A change of the diff, of `applies_to` or of the read tool can take away what a rule needs, and today
nobody notices until real reviews go wrong.

Owner decision, 2026-12-21: what has to be tested is whether the right files reach the context, and a failure breaks the build. How a model
judges is not part of the tests of YAAR.

## What Changes
- **Reference set** `demo/reference/`: five synthetic best practice rules (interface design, technology behind an interface, responsibility of
  a class, hidden failures, one workflow per use case) and small pull requests for them, each with the files before and after the change.
- **`ReferenceContextTests`** in the normal test run: every case runs through the real review with a stand-in for the model. It checks what stands
  in the diff, what must not stand there, what `read_file` returns, and that the whole rule stands in the prompt.

## Impact
- New capability `reference-rules`. Tests and demo data only; the product does not change.
- Not part: hits and false positives with real models. That stays with the gym, for the rules of a project.
