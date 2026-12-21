# Proposal: change-opencode-button-labels

## Why

Decision 118: rule work with an assistant gets a second, integrated way without OpenCode ("Find candidates",
"Improve"). Users must see at once which buttons hand the work to OpenCode. Today the next step in the rules table says
only "Add cases" and "Improve", although both open OpenCode.

## What Changes

- The next step in the rules table (and on To do) says "Add cases in OpenCode" and "Improve in OpenCode".
- "Improve in OpenCode" (rule detail, gym) and "Find candidates in OpenCode" (new rules) keep their names.
- Manual chapters 3, 6 and 7 use the new names; decision 118 and roadmap rows 16a–16c are added.

## Impact

- Capability `manager-train`. Manager core (`RuleRowViewModel.Label`), tests, manual.
