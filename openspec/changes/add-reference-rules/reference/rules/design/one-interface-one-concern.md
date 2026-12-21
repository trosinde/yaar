---
id: DESIGN-001
title: One interface, one concern
enabled: true
level: L3
severity: major
tags: [reference, design]
applies_to:
  - "src/**/I*.cs"
sources:
  - docs/plan/roadmap.md (16k, add-reference-rules)
status: draft
sets: [reference]
---

# One interface, one concern

## Objective

A caller depends on every member of an interface it uses. An interface that mixes concerns ties callers to code they do
not need and makes every change and every test double larger.

## Instructions

- Take each interface the change adds or extends.
- Read the whole file with read_file, not only the changed lines. The change shows only three lines around it.
- Group the members by concern and name each group in one or two words.
- For an existing interface, take the largest group as the main group and check only the added members against it.

## Pass when

- All members of a new interface belong to one group.
- Every added member fits the main group of the interface.

## Fail when

- A new interface has two or more groups that can change for different reasons.
- An added member does not fit the main group.

## Do not flag

- Members that need each other, such as Open, Read and Close.
- Interfaces that mirror a framework, a device protocol or another external system.
- Concerns that were mixed before and that the change does not extend.
- The number of members alone.
- Guesses about who calls which member; the callers are not part of the change.

## Finding

- One finding per interface, on the first member that does not fit.
- Name the groups and say which one does not belong.
- Name the interface to create or use instead.
