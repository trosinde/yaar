# Proposal: fix-web-findings-race

## Why
The end-to-end test of 20.12.2026 found it: the page Findings sometimes answered with an error. Since change unify-finding-decisions the findings
are read on another thread, with the database context of the request, while the frame of the page reads the projects with the same
context. A context serves one operation at a time.

## What Changes
- Reading and deciding findings on another thread uses a database context of its own.

## Impact
- Code: `ReviewBoard`. No change of data.
