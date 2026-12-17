---
id: DEMO-003
title: Dispose disposable fields
enabled: true
level: L3
severity: critical
tags: [demo, resources]
applies_to:
  - "src/**/*.cs"
sources:
  - https://docs.example.local/guidelines/resources
model: gpt-4.1
status: observe
sets: [demo, resources]
owner: team-demo
---

# Dispose disposable fields

## Objective

A class that owns a disposable field must release it, otherwise handles leak.

## Instructions

- Check added classes with fields of a type that implements `IDisposable`.

## Pass when

- The class implements `IDisposable` and disposes every owned field.

## Fail when

- The class owns a disposable field and never disposes it.

## Do not flag

- Fields injected through the constructor that the class does not own.

## Context

The extra front matter field `owner` is unknown to YADE and is kept and ignored.

## Finding

Each finding contains the affected file and line, the violated principle, the source and a recommended fix.
