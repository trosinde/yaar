---
id: ERROR-001
title: A failure is not a result
enabled: true
level: L3
severity: major
tags: [reference, errors]
applies_to:
  - "src/**/*.cs"
sources:
  - docs/plan/roadmap.md (16k, add-reference-rules)
status: draft
sets: [reference]
---

# A failure is not a result

## Objective

"Could not be read" and "nothing there" are different answers. A caller that cannot tell them apart decides wrongly.

## Instructions

- Look at every catch block and every fallback value the change adds.
- Ask what the caller sees when the call failed.

## Pass when

- The failure reaches the caller as an exception, a state or a message of its own.

## Fail when

- A failure becomes an empty list, 0, false or null, and the caller cannot tell it from a real answer.

## Do not flag

- A missing file that means "nothing stored yet".
- Cancellation while the program ends.

## Finding

- The failure, the value it turns into and the wrong conclusion of the caller.
- The way to keep both apart.
