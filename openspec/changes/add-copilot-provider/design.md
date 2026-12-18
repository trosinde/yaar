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

## D5 Model names across providers
A rule stores the id it was released with, e.g. `copilot/claude-sonnet-5.5` after training with Copilot, while the
pipeline only has the endpoint (`azure_ai/claude-sonnet-5-5`). `ModelCatalog.Require` therefore matches by name:
the part after the last `/`, lower case, `.` and `_` as `-`. Among the models with that name the preferred provider
wins (Copilot when both are on), then the exact id. The gym measures each resolved model once. Ids that differ in more
than that do not match and stay an "unknown model" error that lists the available ones.

## D6 Setup
Step 2 "Model source": 1 endpoint, 2 GitHub Copilot, 3 both; Enter keeps the current choice. It writes
`"copilot": { "enabled": … }`; with 2 it removes `baseUrl`, and step 3 (API key and endpoint) is skipped. Settings
without `baseUrl` are valid only with Copilot on.
