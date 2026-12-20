# Proposal: polish-prices

## Why

Settings › Models and prices showed "no price" for all 31 models of the owner (test of 19.12.2026), so costs and the
"cheapest model first" order of the gym had nothing to go on. Prices could only be typed into `models.json` by hand.
The owner wants a button that fills public list prices as an order of magnitude, and prices he can overwrite with the
company's real ones.

## What Changes

- Core `ReferencePrices`: public list prices (USD per million tokens, standard tier, short context) of the current
  Anthropic and OpenAI models with date and sources; matched by name without provider prefix (`azure_ai/gpt-6.1-sol`
  → `gpt-6-1-sol`) and for dated deployments. GitHub Copilot models get no token price: the Copilot plan bills them.
- Application `PriceService`: read with source, "Update pricing" (sets list prices, never changes own ones), own price,
  remove. `models.json` entries carry `"source": "reference <date>"` or `"own"`; an entry without source was written by
  hand and counts as own. The reader of `models.json` is unchanged.
- Manager, Settings › Models and prices: button "Update pricing", prices editable in the table (stored as own), column
  Source (list price with date, own, Copilot plan, no price).

## Impact

- Capability `model-prices` (new). Decision 61. Manual chapter 11.
- The list is part of the release; it is checked again with every release (task in the release checklist).
