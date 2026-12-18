## ADDED Requirements

### Requirement: Copilot errors are reported, not thrown
Errors of the GitHub Copilot runtime SHALL be reported like other model errors, and a missing sign-in SHALL be
explained with how to sign in.

#### Scenario: Not signed in
- **WHEN** `yade setup` checks the models with GitHub Copilot as source and no user is signed in
- **THEN** it prints that the user is not signed in to GitHub Copilot and how to sign in, without a stack trace
