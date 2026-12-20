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

## GitHub Copilot as a second source

`yade setup` asks for the model source: 1 endpoint (API key), 2 GitHub Copilot, 3 both. With 2 no API key and no
endpoint are needed; an endpoint already set up stays in `models.json` as `"endpoint": { "enabled": false }` and comes
back with 3 or 1 without entering its URL again. Afterwards `yade models copilot on|off` switches Copilot alone
(`off` uses the endpoint again).

`yade models copilot on` offers the models of your own GitHub Copilot license next to the endpoint's, as
`copilot/<id>` (for example `copilot/claude-sonnet-4.5`). Use them like any other model: in `gym.models`, as a rule's
`model`, with `--models`. Calls count against your Copilot plan, not against the shared API key.

- Sign-in: `yade setup` (or `yade models copilot login`) signs in once per computer with a code in the browser (device flow of the Copilot runtime); a sign-in of the GitHub Copilot CLI or a token in `YADE_COPILOT_TOKEN` work too.
- Each call runs in its own Copilot session with YADE's prompt, only YADE's read tools, no configuration of the
  current folder and every other permission (shell, write, web) refused.
- Prices: Copilot bills requests, not tokens; costs show as `unknown` unless you add a price for `copilot/<id>`.
- `yade setup` lists the Copilot models but does not probe them. `yade models copilot off` switches them off.

### Same model, other provider

Rules keep the id they were released with. When that provider is not set up, the same model of the other provider is
used, matched by name: the part after the last `/`, lower case, `.` and `_` as `-`. So `copilot/claude-sonnet-5.5`
(trained locally) runs as `azure_ai/claude-sonnet-5-5` in the pipeline and the other way round. Models whose names
differ in more than that do not match; the error lists the available ids.

### Both providers on: the endpoint first, Copilot as the fallback

With both on (decision 38), a rule runs on the endpoint whenever the endpoint offers its model, even when the rule was
released with `copilot/<id>`. Only when that call fails – an error status of the endpoint (for example its budget is
used up), no network or a time-out – the same model is asked once through GitHub Copilot. A wrong or invalid answer
is the model's answer and is not retried elsewhere. Models only Copilot offers run on Copilot. Costs of calls
answered by Copilot show as `unknown` unless `models.json` has a price for `copilot/<id>`.

## No model access

API key and GitHub Copilot are optional (decision 87). `ModelAccessRule.Of` in `Yade.Application` is the only place that
decides whether there is model access: an endpoint that is switched on and has a key, or GitHub Copilot switched on with a
known sign-in. `yade setup` choice 4 ("none for now") writes `"endpoint": { "enabled": false }` and
`"copilot": { "enabled": false }`; URL, key variable and prices stay. `YadeEnvironment.OpenModels` refuses before any
request. With both sources and only one usable, the usable one is taken. YADE Web asks the same rule per project with the
project's endpoint and key.
