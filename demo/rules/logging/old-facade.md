---
id: DEMO-005
title: Old logging facade
enabled: false
level: L2
severity: minor
tags: [demo, logging]
sources:
  - https://docs.example.local/guidelines/logging
status: deprecated
---

# Old logging facade

## Objective

Replaced by the structured logging rule; kept for history.

## Instructions

- Check calls of the old logging facade.

## Pass when

- No call of the old facade is added.

## Fail when

- A call of the old facade is added.

## Finding

Each finding contains the affected file and line, the violated principle, the source and a recommended fix.
