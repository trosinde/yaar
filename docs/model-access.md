# Model access

One OpenAI-format endpoint and one API key serve the models of all vendors (see `docs/spikes/model-endpoint.md`).

## Settings

`models.json`, found by `--models <file>`, else the environment variable `YADE_MODELS`, else
`<LocalApplicationData>/yade/models.json`. It stays on the machine and is never committed; `demo/models/models.json`
is a synthetic example.

```json
{
  "baseUrl": "https://llm.example.local/v1",
  "apiKeyEnv": "YADE_API_KEY",
  "prices": { "model-a": { "inputPerMillion": 1.0, "outputPerMillion": 4.0 } }
}
```

- `baseUrl`: required, http or https, no user information. The host alone is enough
  (`https://llm.example.local` becomes `.../v1`); a pasted `/anthropic`, `/v1/messages` or
  `/chat/completions` is reduced to `/v1`. Anthropic models need no separate endpoint: they answer on the OpenAI format.
- `apiKeyEnv`: name of the environment variable with the key (default `YADE_API_KEY`). The key is never in the file,
  in output or in logs. If the variable is not set, the key is read from the YADE key store (DPAPI-protected file).
- `prices`: USD per million tokens. The endpoint lists no prices. A model without a price works, its cost is
  reported as unknown.

`yade setup` asks for the endpoint and the key, then lists the models and sends each one a tiny request:
`OK` or `FAIL <reason>` per model and `n of m models available.`

## Commands

```text
yade models list [--models <file>]
yade models select --project <name>       # numbered list; writes gym.models into the rule repository's yade.json
yade models key set [--models <file>]     # reads the key from standard input
yade models key clear [--models <file>]
```

The key is stored in `%LOCALAPPDATA%\yade\keys\`, encrypted with Windows DPAPI for the current user. Example:
`$env:YADE_API_KEY | yade models key set`, then clear the variable.

One line per model: `id  max input  max output  price`, e.g. `model-a  1000000  128000  1.00/4.00 USD per 1M`.

## Gateway behavior

- One request per rule: `POST <baseUrl>/chat/completions`, forced JSON, `max_completion_tokens`.
- A markdown fence around the JSON is removed; anything that is not a JSON object fails the call.
- Read tools (`IReadTool`) are offered to the model; their results are sent back, at most 8 rounds.
- Tokens and cost are summed over all rounds. Cost is an estimate from the three standard usage counters.
- Model ids are used exactly as `/v1/models` lists them. An unknown id is an error that lists the known ones.
