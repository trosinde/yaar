## ADDED Requirements

### Requirement: Setup assistant without model access
"Model source" SHALL offer "None for now" besides endpoint, GitHub Copilot and both. With it "Next" SHALL go on without endpoint, key
or sign-in, "Models" and "Gym models" SHALL say "Needs model access" without being required, and the assistant SHALL not open again at
the next start because of it. This changes the requirement "Setup assistant with five steps".

#### Scenario: Finish without access
- **WHEN** the user chooses "None for now", adds a project and goes on to "Done"
- **THEN** "To do" opens, the tray icon is not red and its text ends with "no model access"

#### Scenario: Copilot without sign-in
- **WHEN** "GitHub Copilot" is chosen and the user does not sign in
- **THEN** the assistant goes on and the state is "Not signed in to GitHub Copilot", the same as without access

### Requirement: Reason for missing actions
Without model access Rules, Gym, Open pull requests and To do SHALL show the line "No model access: reviews and training are off."
with "Set up model access", which opens Settings › Model source. The line and the hidden actions SHALL follow a change of the
source, key or sign-in without a restart.

#### Scenario: Key stored
- **WHEN** the user stores an API key in the settings and goes back to Rules
- **THEN** the line is gone and the training buttons are shown

#### Scenario: Key refused
- **WHEN** a measurement fails because the endpoint refuses the key
- **THEN** the error is shown and the buttons stay
