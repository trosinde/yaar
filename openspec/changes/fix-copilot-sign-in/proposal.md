# Proposal: fix-copilot-sign-in

## Why
The owner chose GitHub Copilot as the only model source in `yade setup` on a computer without a Copilot sign-in. The
model check crashed with an unhandled `RemoteRpcException` ("Not authenticated") and a stack trace. Errors of the
Copilot runtime are not `InvalidOperationException`, so no caller (setup, models list, gym, review) catches them.

## What Changes
- `CopilotBackend` turns every error of the Copilot runtime into an `InvalidOperationException`; "not authenticated"
  becomes "not signed in to GitHub Copilot".
- `yade setup` explains it in plain words: "You are not signed in to GitHub Copilot on this computer." and how to sign
  in (`copilot login` or `YADE_COPILOT_TOKEN`), then continues instead of crashing.
- In the gym a Copilot error is a failed run with its message, like an endpoint error.

## Impact
`src/Yade.Copilot/CopilotBackend.cs`, `src/Yade.Cli/ModelAccess.cs`, `src/Yade.Cli/SetupCommand.cs`, test.
