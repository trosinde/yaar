# Models and costs

## Two sources

| | API key endpoint | GitHub Copilot |
|---|---|---|
| What you need | key and address from whoever runs the endpoint | your own GitHub Copilot license |
| Who pays | the shared key of the team | your Copilot plan (premium requests) |
| Model names | as the endpoint lists them, e.g. `azure_ai/claude-sonnet-5-5` | `copilot/<id>`, e.g. `copilot/claude-sonnet-5.5` |
| Cost shown | in USD, from the prices in the settings | `unknown` – Copilot counts requests, not tokens |
| Good for | the pipeline (planned), shared use | measuring and reviewing on your own computer |

Choose in `yade setup` (step "2/5 Model source"): 1 endpoint, 2 Copilot, 3 both. With 2 the endpoint address is
kept, only switched off; choose 3 later to use both again without typing it. Later, switch Copilot alone:

```text
yade models copilot on
yade models copilot off
yade models copilot login     sign in with a code in the browser (once per computer)
```

See all models you can use:

```text
yade models list
```

## The same model from both sources

A rule keeps the model it was released with. If that source is not set up on a computer, YADE uses the **same model
from the other source**: `copilot/claude-sonnet-5.5` and `azure_ai/claude-sonnet-5-5` count as the same model. So
you can measure with your Copilot license and the pipeline runs the rule through the endpoint.

With **both** sources on, the endpoint is used first. Only when an endpoint call fails – for example its budget is
used up, the network is gone or it times out – YADE asks the same model through your Copilot license. A wrong answer
of the model is not retried elsewhere.

Two ids are the same model when the part after the last `/` is equal, ignoring upper/lower case and `.`/`_`/`-`.

## Choosing the models of a project

```text
yade models select --project demo
```

You pick the **gym models** – those the gym compares – from a numbered list. They are stored in `yade.json` of the rule
repository, so the whole team measures with the same models. The **default model** is used by rules without a model of
their own; `yade projects edit demo` changes it.

Tip: choose two or three models of different price. The gym starts with the cheapest and only tries the next if needed.

## Prices

Endpoints do not tell prices. To see costs, add them to your model settings (`%LOCALAPPDATA%\yade\models.json`), in USD
per million tokens:

```json
"prices": { "model-a": { "inputPerMillion": 1.0, "outputPerMillion": 4.0 } }
```

Without a price, the cost is shown as `unknown`; everything else works. `gym show` computes older results with
today's prices and marks them `≈`.

## Your API key

The key is stored encrypted for your Windows user (`%LOCALAPPDATA%\yade\keys`), never in a file of a repository and
never in any output. Change or remove it:

```text
yade models key set      (paste the key, then Enter)
yade models key clear
```

An environment variable `YADE_API_KEY` takes precedence over the stored key.

Details on the settings file and how calls are made: [model-access.md](../model-access.md).
