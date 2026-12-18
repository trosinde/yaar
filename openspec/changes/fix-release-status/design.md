# Design: fix-release-status

## D1 Fingerprint
SHA-256 of the rule file with line endings unified and the front matter lines `status:`, `model:`, `level:`,
`severity:` removed; written as `ruleFingerprint` into new result files. Staleness of the rule file = fingerprint
differs. Test cases keep the time check.

## D2 Older result files
Without fingerprint the rule's change time is the newest commit touching it whose subject does not start with
`Release ` or `Demote `; with local changes the file time, as before.

## D3 Demotion
`release --status observe` on a `released` rule: no result file, no gates, no staleness check; staged changes still
stop it. The model stays.
