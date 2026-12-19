# Proposal: show-gym-run-states

## Why

Owner test of 19.12.2026: three cases, two columns with empty boxes. In one the rule had run five times and found nothing,
the other had never started because gate 1 had failed. Both looked the same, so it seemed that only the first case ran.
The UI guideline already asks for different boxes; the page drew all of them as text in one colour.

## What Changes

- A run has one of five states with a shape of its own: did what it should, ran but did not, skipped, model not reached,
  waiting. The legend uses the same boxes.
- Below the boxes of every case stands the result: "0 of 5", or "skipped, gate 1 failed". The reason stands at the model it
  belongs to, not above the column: another model may have run the same case.
- A model that is done no longer says "running" while the next one is measured.

## Impact

- Capability `manager-train`. Core (`ModelResult.SkipReason`), manager core, gym page, UI guideline, manual chapter 7.
- The command line keeps its output: it lists only cases that ran.
