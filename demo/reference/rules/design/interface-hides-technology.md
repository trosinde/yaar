---
id: DESIGN-002
title: An interface does not show its technology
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

# An interface does not show its technology

## Objective

Whoever uses an interface must not need to know the database, the protocol or the library behind it. Otherwise the technology cannot be replaced.

## Instructions

- Look at parameters, return types and names of members that the change adds to an interface.

## Pass when

- Types and names come from the domain or the base library.

## Fail when

- A member takes or returns a type of a database, transport or vendor library, such as `SqlDataReader` or `HttpResponseMessage`.
- The name of a member names the technology, such as `LoadFromSql`.

## Do not flag

- Interfaces whose purpose is that technology, such as a factory for database connections.
- `Stream`, `CancellationToken` and other general types of the base library.

## Finding

- The member, the type or name that shows the technology, and the domain type to use instead.
