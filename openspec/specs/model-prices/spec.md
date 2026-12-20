# model-prices Specification

## Purpose

Prices of the models: public list prices on request and the local price list that every cost estimate uses (decision 61). Introduced by `polish-prices`.

## Requirements

### Requirement: List prices on request
"Update pricing" SHALL set the public list price for every model that has one and no own price, SHALL never change an
own price and SHALL name the models without list price; GitHub Copilot models SHALL get no token price.

#### Scenario: Azure model with provider prefix
- **WHEN** the model `azure_ai/claude-opus-5-5` has no price and the user presses "Update pricing"
- **THEN** its price is 4.00 / 20.00 USD per million tokens with source "list price <date>"

### Requirement: Own prices
A price the user enters SHALL be stored as own price and SHALL win over the list price until the user removes it.

#### Scenario: Company agreement
- **WHEN** the user enters 3.20 and 16.00 for a model and presses "Update pricing" afterwards
- **THEN** the model keeps 3.20 / 16.00 with source "own"
