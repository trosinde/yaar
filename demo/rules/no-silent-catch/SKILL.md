---
name: no-silent-catch
description: Flags catch blocks that neither log nor rethrow the exception.
model: gpt-4.1-mini
level: L2
severity: action_required
status: draft
sets: [demo]
applies_to: ["**/*.cs"]
---

# Rule

- Success: every catch block logs the exception or rethrows it.
- Failure: a catch block swallows the exception silently.
- Exception: expected cancellation during shutdown (`OperationCanceledException`).
