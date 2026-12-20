# Proposal: add-copilot-sign-in

## Why
With GitHub Copilot as model source, YADE expected a sign-in of the GitHub Copilot CLI or a token. An inexperienced
user does not have the Copilot CLI and got "not signed in". The owner wants YADE to do the sign-in itself, through the
Copilot SDK, in the setup.

## What Changes
- `yade setup`, step "4/5 Model check": with Copilot on and nobody signed in, YADE asks "Sign in now with a code in the
  browser? [Y/n]", shows the page and the one-time code, opens the page, waits for the confirmation and then lists the
  models. The Copilot runtime stores the sign-in for this computer.
- `yade models copilot login` does the same at any time (and switches Copilot on when it is off).
- Messages point to `yade models copilot login` instead of the Copilot CLI.

## Impact
`CopilotBackend` (`IsSignedInAsync`, `SignInAsync` with `account.authenticate` of the SDK, experimental API),
`ModelAccess`, `SetupCommand`, `ModelsCommand`, `CommandLine`, manual chapters 2, 3, 9, 10, 11, `docs/model-access.md`,
decision 36, test.
