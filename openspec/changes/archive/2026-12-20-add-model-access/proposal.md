# Proposal: add-model-access

## Why

Every rule runs with its own model. The concept (section 3, "Model Catalog" and "Model Gateway") asks for a list
of offered models with prices, one call per rule with forced JSON, read tools, and token and cost per call. The
spike (`docs/spikes/model-endpoint.md`) showed that one OpenAI-format endpoint and one key serve all vendors, that
`/v1/models` lists the models but has no prices, and that a model may wrap JSON in a markdown fence.

## What Changes

- `Yaar.Core.Models`:
  - `ModelSettings`: `models.json` with the base URL and the price list (USD per million tokens).
  - `ModelCatalog`: models from `GET <baseUrl>/models`, joined with the price list. An unknown model is an error
    that lists the known ones.
  - `ModelGateway`: one call per rule on `POST <baseUrl>/chat/completions`, forced JSON (fences removed, content
    checked), read tools in a loop with a round limit, token and cost per call and in total.
  - `ApiKey`: key from an environment variable; never stored, never printed.
- `yaar models list [--models <file>]`: models with limits and price.
- Not in this change: the read tools themselves (file, search, draw.io), Windows credential store (open task 4.1),
  findings schema (later changes), rate limits and retries.

## Impact

- New capability `model-access`. No new package: `HttpClient` and `System.Text.Json`.
- The base URL and the prices are machine settings outside the repository (`models.json` in the local
  application data folder or `--models` / `YAAR_MODELS`). Only a synthetic example lives in `demo/models/`.
