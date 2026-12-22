---
id: ARCH-002
title: Code follows its design document
enabled: true
level: L4
severity: major
tags: [reference, architecture]
applies_to:
  - "src/**/*.cs"
sources:
  - docs/plan/roadmap.md (16n, add-list-folder)
status: draft
sets: [reference]
---

# Code follows its design document

## Objective

The design document next to the code says who may do what. Code that does something else makes the document wrong, and the next change builds on it.

## Instructions

- For each changed file call list_folder on `docs` in the same folder. If there is none, try one folder up, at most 3 times.
- Read the files whose names start with `design` with read_file and compare the change with their statements.

## Pass when

- The change does what the design document says, or something it does not speak about.

## Fail when

- The change contradicts a statement of the design document.

## Do not flag

- No design document found.
- Details the design document does not mention.

## Finding

- The statement of the design document with its file, and what the change does instead.
