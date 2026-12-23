# Proposal: spike-project-knowledge

## Why

Owner request of 22. and 23.12.2026: YAAR names symptoms where the people who know the project name the cause. Their knowledge is
implicit – it stands in their review comments and in the rework that followed, and it is lost after the merge. The owner wants to
capture this knowledge of trusted people and apply it in reviews **without rules**: a comment then says "this was decided in pull
request 42", not "violates rule X".

Nobody knows yet whether that works, what it costs and whether the knowledge carries to code it did not come from. Three studies read on
22.12.2026 support the idea only in part (design, "What is known"). So it is tried before anything is built.

## What Changes

- A spike on the owner's computer with two steps, named by the owner:
  - **Capture** – completed pull requests run one by one, oldest first, through the component; project knowledge comes out.
  - **Replay** – that knowledge is played on the same and on other pull requests, and the program counts whether a model then remarks
    the same things as the people did.
- A console program in `spikes/project-knowledge/`, built from the parts that would run later (collector, capture, knowledge store,
  replay, scoring), and a report `docs/spikes/project-knowledge.md`.
- Token use and cost of **both** steps per pull request, as average and as sum, next to what the knowledge brought.
- **No product code.** Manager, command line, YAAR Web, rules, gym and the rule repository stay as they are. The spike posts nothing.
- All data of real pull requests stays on the owner's computer; the report in this repository holds counts, tokens and cost only.
- The report ends with go or no-go and the decision text for `docs/decisions.md`.

Expected after a go, as a change of its own: `add-project-knowledge` (capture at every completed pull request, the knowledge files in the
rule repository, review from project knowledge, ageing).

Docs: not affected – no product code, nothing users see changes.

## Capabilities

### New Capabilities

- `project-knowledge`: implicit knowledge of trusted reviewers, captured from completed pull requests and applied in reviews without rules.
  In this change only the condition under which it may be built, and the limits of the spike.

### Modified Capabilities

None.

## Impact

- New folder `spikes/project-knowledge/` (not in `Yaar.slnx`, not shipped; a workflow of its own builds it and runs its self test), new report `docs/spikes/project-knowledge.md`.
- Reads through `Yaar.Application` and `Yaar.Core` as they are: completed pull requests and their threads, the repository cache, the model
  gateway with its prices. Nothing in `src/` changes.
- Model cost on the owner's side: bounded by a trial of 10 pull requests per step and an estimate before the rest.
- No screen changes.
