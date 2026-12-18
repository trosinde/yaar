# Design: add-copilot-provider

## D1 Where
`Yade.Core` stays free of the SDK: it only knows `IModelBackend` (prefix, list, run, probe). `Yade.Copilot` implements
it; the CLI creates it through `ModelAccess` when `models.json` has `"copilot": { "enabled": true }` (or `true`).

## D2 Session per call
`CopilotClient` in `CodingAgent` mode (uses the user signed in to the Copilot CLI; `YADE_COPILOT_TOKEN` as GitHub
token instead). Per call: `CreateSessionOptions` with `Model` = id without prefix, `SystemMessage` mode `Replace` with
YADE's prompt, `EnableConfigDiscovery = false`, an empty temporary working folder, `Tools.Definitions` = YADE's read
tools as `AIFunction`, `Tools.AvailableTools` = only their names, `Permissions.OnRequest` approves `custom-tool` and
rejects everything else. `SendAndWaitAsync` with a 5 minute limit; the answer goes through the same JSON parsing as the
endpoint. Tokens from `AssistantUsageEvent`; cost only with a price for `copilot/<id>`.

## D3 Failure
A Copilot model list that cannot be loaded stops with a message naming the sign-in, `YADE_COPILOT_TOKEN` and
`yade models copilot off`.

## D4 Not covered by CI
CI has no Copilot sign-in: the SDK path is compiled, routing and settings are tested with a fake backend. The owner
checks the real calls (task 2.1).
