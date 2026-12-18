## ADDED Requirements

### Requirement: GitHub Copilot sign-in
YADE SHALL sign the user in to GitHub Copilot itself with a one-time code in the browser, in `yade setup` when Copilot
is a model source and nobody is signed in, and with `yade models copilot login` at any time.

#### Scenario: Setup without sign-in
- **WHEN** `yade setup` checks the models with GitHub Copilot as source and nobody is signed in
- **THEN** it offers the sign-in, shows the page and the code, and lists the Copilot models after the confirmation

#### Scenario: Login without settings
- **WHEN** `yade models copilot login` runs before `yade setup`
- **THEN** it says to run `yade setup` first and exits with 1
