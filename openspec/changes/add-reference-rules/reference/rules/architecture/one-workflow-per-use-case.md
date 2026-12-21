---
id: ARCH-001
title: One workflow per use case
enabled: true
level: L4
severity: major
tags: [reference, architecture]
applies_to:
  - "src/**/*.cs"
sources:
  - docs/plan/roadmap.md (16k, add-reference-rules)
status: draft
sets: [reference]
---

# One workflow per use case

## Objective

Each use case has one implementation. A second one drifts apart from the first and forgets its checks.

## Instructions

- For each class the change adds, find its use case in the table under Context.
- Read the file named there with read_file and compare steps, checks and order.

## Pass when

- The change calls the workflow named under Context.

## Fail when

- The change implements a use case of the table a second time, also under another name.

## Do not flag

- Thin wrappers that only pass the call on.
- Use cases that are not in the table.

## Context

| Use case | Implementation |
|---|---|
| Release an order | `src/Demo/Orders/OrderRelease.cs` |

## Finding

- The existing implementation with its file, and the step or check that is missing in the new one.
