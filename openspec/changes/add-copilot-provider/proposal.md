# Proposal: add-copilot-provider

## Why
The shared API key hit its token limit. Local runs on several computers would all spend that key. The owner wants his
own GitHub Copilot license as a model source, through the Copilot SDK, as he does in other tools (decision 32).

## What Changes
- New project `Yade.Copilot` with `CopilotBackend` on `Microsoft.Copilot.SDK`: lists the Copilot models as
  `copilot/<id>`, runs one session per call with YADE's system prompt and read tools only.
- `Yade.Core`: interface `IModelBackend`; `ModelGateway.Backend` routes `copilot/…` models there; `ModelCatalog.With`
  adds the backend's models; `ModelSettings.Copilot` from `"copilot": { "enabled": true }`.
- CLI: `yade models copilot on|off`; every command that uses models (list, setup check, project dialogue, gym measure
  and classify, review run) sees the Copilot models when switched on. Setup does not probe them (each call counts).
- `yade setup` asks for the model source: endpoint (API key), GitHub Copilot, or both. With Copilot only no API key
  and no endpoint are needed.
- Provider-neutral model names (decision 33): a rule measured with one provider runs with the other. Ids match by name
  (`azure_ai/claude-sonnet-5-5` = `copilot/claude-sonnet-5.5`); with both, local runs prefer Copilot.
- Docs: `docs/model-access.md`, decisions 32 and 33, `CLAUDE.md`.

## Impact
New dependency `Microsoft.Copilot.SDK` 2.0.15 (with its Copilot runtime) only in `Yade.Copilot`; release zip grows by
the runtime. No change for users who leave it off.
