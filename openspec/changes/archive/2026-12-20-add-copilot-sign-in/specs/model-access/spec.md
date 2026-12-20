## ADDED Requirements

### Requirement: GitHub Copilot sign-in
YAAR SHALL sign the user in to GitHub Copilot itself with a one-time code in the browser, in `yaar setup` when Copilot
is a model source and nobody is signed in, and with `yaar models copilot login` at any time.

#### Scenario: Setup without sign-in
- **WHEN** `yaar setup` checks the models with GitHub Copilot as source and nobody is signed in
- **THEN** it offers the sign-in, shows the page and the code, and lists the Copilot models after the confirmation

#### Scenario: Login without settings
- **WHEN** `yaar models copilot login` runs before `yaar setup`
- **THEN** it says to run `yaar setup` first and exits with 1
