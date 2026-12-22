# Design: add-demote-reason

- **D1 Commit message, not rule file.** In the file the reason would stay after the correction and be wrong. The history keeps it with date
  and author.
- **D2 One line.** `Demote <id> to draft: <reason>`; line breaks become spaces. The prefix stays, so the commit does not age a measurement.
- **D3 Only for a step back.** A release has its own message with the gate results.
- **D4 No foreign changes.** When the rule file has uncommitted changes, the skill sets the status without a commit.
