# Design: add-model-access

## D1 Settings file

`models.json`, location: `--models <file>`, else environment variable `YAAR_MODELS`, else
`<LocalApplicationData>/yaar/models.json`.

```json
{
  "baseUrl": "https://llm.example.local/v1",
  "apiKeyEnv": "YAAR_API_KEY",
  "prices": { "model-a": { "inputPerMillion": 1.0, "outputPerMillion": 4.0 } }
}
```

`baseUrl` is required (http or https, no user information). `apiKeyEnv` is the name of the environment variable
with the key (default `YAAR_API_KEY`); the key itself is never in the file. Prices are USD per million tokens,
never negative. The file holds no real prices in the repository; the owner fills them locally.

## D2 Catalog

`GET <baseUrl>/models` (OpenAI list format, spike). Each entry gives `id`, `max_input_tokens`,
`max_output_tokens` (both optional). The id is used exactly as listed (spike finding 1). A model without a price
entry is listed with price `none` and its cost is reported as unknown, never as 0. `Require(id)` throws
`unknown model '<id>'; available: <ids>` (sorted, no silent fallback).

## D3 Gateway call

`POST <baseUrl>/chat/completions` with `response_format: {"type":"json_object"}` and
`max_completion_tokens` (spike finding 4). The answer is the message content:

- A markdown fence around the JSON is removed (spike finding 2); the rest must parse as a JSON object, otherwise
  the call fails with `model <id> did not return a JSON object`. The raw text is kept in the result.
- Tool calls: when the message has `tool_calls`, each is run through the matching `IReadTool`, the result is
  appended as `role: tool` and the model is called again, at most `maxToolRounds` times (default 8), then
  `tool round limit reached`. An unknown tool name is answered to the model as an error text, not thrown.
- Usage: `usage.prompt_tokens` and `usage.completion_tokens` of every round are summed (spike finding 5).
  Cost = tokens / 1,000,000 × price, `decimal`, USD. Missing usage counts as 0 and sets `UsageMissing`.

## D4 Errors and secrets

A non-success status fails with `model endpoint answered <status>` plus the first 200 characters of the body.
Neither messages nor results contain the key; it is only set as a header on the request. A missing key fails with
`environment variable <name> is not set`.

## D5 Testability

`HttpClient` is injected; tests use a fake `HttpMessageHandler`. No network access in tests.

## D6 Key source

Order: environment variable (name from `apiKeyEnv`), then the YAAR key store, key
`yaar/<variable>` of the current user: a file in `%LOCALAPPDATA%\yaar\keys\`, encrypted with DPAPI (`ProtectedData`, first-party package `System.Security.Cryptography.ProtectedData`; a P/Invoke to `advapi32` was rejected by CodeQL).
The store sits behind `IKeyStore`; other systems have none and use the environment. `yaar models key set` reads
one line from standard input (not an argument, so the key stays out of shell history).
