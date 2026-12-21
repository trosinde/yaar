# Proposal: add-drawio-review

## Why
Architecture often stands in diagrams. The concept lists "read a draw.io diagram from a PNG" among the tools of a review
(section 3), but it was never built (owner question, 2026-12-21): for a PNG the model gets only "Binary files differ", so a
rule cannot see that a new connection breaks a layer. A PNG exported from draw.io with "Include a copy of my diagram" carries the
whole diagram as XML, so it can be read exactly, without picture recognition.

## What Changes
- For a changed PNG with a draw.io diagram the model also gets the change of the diagram as text: shapes with the box they
  stand in, and connections with direction and label.
- `read_file` gives the same text for such a PNG, and says so when a PNG has no diagram.
- Only content counts: no positions, sizes or colours.
- A finding in a diagram quotes the shape or connection; its comment stands on the file, not on a line.
- Review and gym use the same input.

## Impact
- Capabilities `local-review`, `gym-measure`.
- Code: `Yaar.Core` (`DrawioPng`, `ChangeDiff`, `CommitFiles`, `GitRunner.ReadBlob`, `Reviewer`, `CaseInput`), `Yaar.Application` (excerpt).
- No screen, no new package, no other prompt: measurements stay valid. Rules cost a few more tokens in pull requests with such pictures.
- Not part: `.drawio` and `.drawio.svg` files, pictures without the diagram, diagrams as a source for new rules
  (`add-rule-development-sources`).
