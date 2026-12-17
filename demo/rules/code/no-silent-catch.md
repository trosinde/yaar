---
id: DEMO-001
title: No silent catch
enabled: true
level: L2
severity: major
tags: [demo, error-handling]
applies_to:
  - "**/*.cs"
sources:
  - https://docs.example.local/guidelines/error-handling
model: gpt-4.1-mini
status: draft
sets: [demo]
---

# No silent catch

## Objective

An exception that is swallowed hides failures. Every catch block must log the exception or rethrow it.

## Instructions

- Check every catch block in the added and changed lines.
- Check whether the block logs the exception or rethrows it.

## Pass when

- Every catch block logs the exception or rethrows it.

## Fail when

- A catch block neither logs nor rethrows the exception.

## Do not flag

- Expected cancellation during shutdown (`OperationCanceledException`).

## Finding

Each finding contains:

- Affected file and line.
- The violated principle, in one sentence.
- The source document from `sources`.
- A concrete recommended fix.
