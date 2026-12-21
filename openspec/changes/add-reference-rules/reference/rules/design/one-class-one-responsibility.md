---
id: DESIGN-003
title: One class, one responsibility
enabled: true
level: L3
severity: major
tags: [reference, design]
applies_to:
  - "src/**/*.cs"
sources:
  - docs/plan/roadmap.md (16k, add-reference-rules)
status: draft
sets: [reference]
---

# One class, one responsibility

## Objective

A class that implements interfaces of unrelated tasks changes for unrelated reasons, and every change puts the other tasks at risk.

## Instructions

- Take each class the change adds with interfaces, and each class that gets a new interface.
- Read the whole class with read_file, not only the changed lines.
- Name the task of each interface in a few words. Use its name when its file is not part of the change.

## Pass when

- All interfaces of the class serve one task.

## Fail when

- Two interfaces of a new class serve tasks that change for different reasons.
- An added interface does not fit the task the class had before.

## Do not flag

- The number of interfaces alone; an analyzer counts better.
- General interfaces of the base library, such as `IDisposable`, `IEquatable<T>` or `IReadOnlyList<T>`.
- Classes that only pass calls on to others.
- Tasks that were mixed before and that the change does not extend.

## Finding

- The line that names the interface that does not fit.
- The tasks of the class, and which one should move into a class of its own.
