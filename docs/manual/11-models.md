# Models and costs

## Two sources

| | API key endpoint | GitHub Copilot |
|---|---|---|
| What you need | key and address from whoever runs the endpoint | your own GitHub Copilot license |
| Who pays | the shared key of the team | your Copilot plan (premium requests) |
| Model names | as the endpoint lists them, e.g. `azure_ai/claude-sonnet-5-5` | `copilot/<id>`, e.g. `copilot/claude-sonnet-5.5` |
| Cost shown | in USD, from the prices in the settings | `unknown` – Copilot counts requests, not tokens |
| Good for | the pipeline, shared use | measuring and reviewing on your own computer |

Settings › **Model source** sets the source – GitHub Copilot, the endpoint, both, or none for now – with the same form as the setup
assistant:

![Settings › Model source: the model source, the endpoint address and the API key with Save, and below the line the key variable and Clear key](images/settings-models.png)

- **Endpoint** – the address of the endpoint; the host is enough.
- **API key** – paste it; **Save** stores it encrypted for your Windows user, never in a repository, and it is never shown.
  The line below the field says where the key comes from; an environment variable with the key variable's name takes
  precedence over the stored key. **Clear key** removes the stored key.
- **Key variable** – the name of the environment variable that may hold the key (default `YADE_API_KEY`, saved with
  **Save** as `apiKeyEnv` in `models.json`). A key stored for the old name is not moved: enter it again.

An imported settings file can bring another endpoint. Then YADE does not use your stored key there by itself: the endpoint
arrives switched off until you have looked at the address, chosen the source again and saved.

Settings › **Models** tests the models: **Check models** lists them and sends each endpoint model a tiny question. With GitHub
Copilot, **Sign in to GitHub Copilot** signs you in once per computer, with a code in the browser.

With **both**, the endpoint is used first. Only when an endpoint call fails – its budget is used up, the network is
gone, a time-out – YADE asks the same model through your Copilot license. A wrong answer of a model is not retried
elsewhere.

## Without model access

Key and GitHub Copilot are both optional. Choose **None for now** under Settings › **Model source**, or leave the key or the
sign-in out. Then YADE hides every button that would call a model and says so in one line, "No model access: reviews and
training are off.", with **Set up model access**.

| | with model access | without |
|---|---|---|
| Rules, examples, wiki, stored measurements | yes | yes |
| Release a rule with a passed measurement, demote | yes | yes, choose level and severity by hand |
| Measure, improve, add cases, new rules, propose level and severity | yes | hidden |
| Open pull requests, findings that are already there, decisions | yes | yes |
| Start a review, scheduled run, looking for new pull requests | yes | hidden or skipped |
| Reports and costs | yes | yes |

As soon as a key is stored or GitHub Copilot is signed in, the buttons are back, without a restart. An endpoint that does
not answer or refuses the key is something else: the buttons stay and the call says what is wrong.

Results of a review stay on the computer that made it. Without model access you therefore see no findings of your
colleagues in the YADE Manager; in YADE Web you do.

## The same model from both sources

A rule keeps the model it was released with. If that source is not set up on a computer, YADE uses the **same model
from the other source**: `copilot/claude-sonnet-5.5` and `azure_ai/claude-sonnet-5-5` count as the same model (the
part after the last `/`, ignoring upper/lower case and `.`, `_`, `-`). So you can measure with your Copilot license and
the pipeline runs the rule through the endpoint.

## Prices

Endpoints do not tell prices. Settings › **Models** › **List models** (below the line) lists all models of your sources with
their price in USD per million tokens (input and output):

![Settings › Models: the model check and below the line the prices of model-a, model-b, gpt-4.1-mini and gpt-4.1 per million input and output tokens](images/settings-prices.png)

**Update pricing** fills the public list price of every model YADE knows (Anthropic and OpenAI models, also behind a
provider prefix such as `azure_ai/`), as of the date in the column **Source**. These are list prices of the standard
tier – an order of magnitude; your company's agreement, Azure region or cached tokens can differ. Models without a list
price are named; GitHub Copilot models get none, because the Copilot plan bills them by premium requests.

To use your real prices, click a price in the table and type it (dot or comma); it is stored as **own** price and
"Update pricing" never changes it. Empty both fields to remove it. **Open settings file** shows the same in
`models.json`:

```json
"prices": {
  "azure_ai/claude-opus-5-5": { "inputPerMillion": 4, "outputPerMillion": 20, "source": "reference 2026-12-19" },
  "model-a": { "inputPerMillion": 0.10, "outputPerMillion": 0.40, "source": "own" }
}
```

An entry without `source` counts as own.

Without a price the cost is shown as `unknown`; everything else works, but the gym cannot know which model is
cheapest. Older gym results are computed with today's prices and marked `≈`.

## Gym models and default model

Which models the gym compares, and the default model for rules without a model of their own, are set per rule
repository on the page **Gym** with **Choose models** ([chapter 7](07-gym.md#choose-the-models)). Choose two or three models of different
price.
