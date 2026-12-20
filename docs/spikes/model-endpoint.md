# Spike: model endpoint

Roadmap change 2 (`spike-model-endpoint`). No product code. Probed with a throwaway script; host and key are not
recorded here (`<base>` = the internal gateway host, key from the environment).

## Questions and answers

| Question | Answer |
|----------|--------|
| Does the endpoint list models? | Yes. `GET <base>/v1/models` returns 10 models (OpenAI list format) with extra fields `mode`, `max_input_tokens`, `max_output_tokens`. **No prices.** The price list stays in YAAR config. |
| Do all vendors answer in the OpenAI format? | Yes. `POST <base>/v1/chat/completions` worked for all 10 models, Anthropic ones included. The separate Anthropic endpoints (`<base>/anthropic`, `<base>/v1/messages`) are not needed. |
| Token usage in the response? | Yes, `usage.prompt_tokens`, `completion_tokens`, `total_tokens` for every model. Extra fields differ per vendor. |

## Models seen

| Model id (as listed) | Max input | Max output |
|----------------------|-----------|------------|
| `azure_ai/claude-haiku-5-5`, `azure_ai/claude-opus-5-5`, `azure_ai/claude-sonnet-5-5` | 1,000,000 | 128,000 |
| `gpt-5.6-luna`, `gpt-5.6-sol`, `gpt-5.6-terra` | 922,000 | 128,000 |
| `azure_ai/gpt-6-luna`, `azure_ai/gpt-6.1-sol`, `azure_ai/gpt-6.1-terra`, `azure_ai/gpt-6.2-sol` | 922,000 | 128,000 |

## Findings that affect `add-model-access`

1. **Use the listed ids exactly.** Claude ids use dashes (`claude-sonnet-5-5`), not dots as in informal lists.
   Newer models carry an `azure_ai/` prefix, older ones do not. The catalog must take ids from `/v1/models`.
2. **Forced JSON** (`response_format: {"type":"json_object"}`) is accepted by all models, but
   `claude-opus-5-5` wrapped the JSON in a markdown fence. The gateway must strip fences and validate against
   the findings schema; never trust the format flag alone.
3. **Tool calls** (`tools`, `tool_choice: auto`) returned a valid `read_file` call with parsed arguments on all
   models. Read tools are feasible through the one format.
4. **Token parameter:** `max_completion_tokens` works for all models; no fallback to `max_tokens` was needed.
5. **Usage details:** only the three standard counters are common. Cache and reasoning counters exist but vary
   by vendor; cost estimation uses the three standard counters (cache savings ignored, so the estimate is an
   upper bound).
6. **Latency:** short calls answered in about 0.5–1.2 s (service time reported by the OpenAI-family models).
   Not measured under load.

## Not covered

- Rate limits and error format on 429/5xx.
- Image input (needed for draw.io PNG in `add-rule-development`).
- Streaming.
- Prompt caching behavior and its price effect.

## Verdict

One OpenAI-format endpoint and one key are sufficient. The catalog can be built from `/v1/models`; prices must be
configured locally. `add-model-access` may proceed.
