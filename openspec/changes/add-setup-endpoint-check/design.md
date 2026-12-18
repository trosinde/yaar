# Design: add-setup-endpoint-check

## D1 Endpoint

`ModelSettings.Normalize` keeps scheme, host and port; an empty path becomes `/v1`; the endings `/v1/messages`,
`/v1/chat/completions`, `/chat/completions` and `/anthropic` become `/v1`; `/models` is removed; any other path stays.

## D2 Setup steps

1. Skills (as before).
2. API key: with a key store (Windows) the key is asked and stored encrypted; empty keeps an existing key. Without a
   store the environment variable is named.
3. Endpoint: asked with the current value as default; reconfiguring keeps prices and the key variable.
4. Model check: list the models, send each `Reply with: ok` (64 output tokens), print `OK`/`FAIL`, seconds and the
   reason; `n of m models available.` Connection problems are explained (DNS, unreachable, timeout, key rejected,
   wrong URL). No key: the check is skipped with a hint.
5. First project: if none exists, ask the name, then the guided dialogue of `yade projects add`; PATH.

## D3 Gym models

`ModelSelection.Choose` shows the models numbered with prices, marks the current ones with `*`, empty keeps them;
`ModelSelection.Write` changes only `gym.models` in `yade.json`. `yade models select --project` writes at once; the
project dialogue writes after its summary.
