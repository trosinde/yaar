# model-access Specification

## Purpose

Access to language models: the catalog of the endpoint, prices, the gateway with one call per rule and the cost estimate. Introduced by `add-model-access`.

## Requirements

### Requirement: Model catalog
The catalog SHALL list the models of the endpoint with their token limits and the price from `models.json`.

#### Scenario: Listed model with price
- **WHEN** the endpoint lists `model-a` and `models.json` has a price for it
- **THEN** the catalog returns `model-a` with its limits and price

#### Scenario: Model without price
- **WHEN** the endpoint lists `model-b` and `models.json` has no price for it
- **THEN** the catalog returns `model-b` without a price and every cost for it is unknown

#### Scenario: Unknown model
- **WHEN** a rule asks for `model-x` that the endpoint does not list
- **THEN** the lookup fails with `unknown model 'model-x'; available: model-a, model-b`

### Requirement: One call per rule with forced JSON
The gateway SHALL send one request with forced JSON and return the JSON object of the answer.

#### Scenario: Plain JSON
- **WHEN** the model answers `{"findings":[]}`
- **THEN** the result holds that object

#### Scenario: Fenced JSON
- **WHEN** the model answers the object inside a markdown code fence
- **THEN** the fence is removed and the result holds the object

#### Scenario: No JSON
- **WHEN** the model answers text that is not a JSON object
- **THEN** the call fails with `model model-a did not return a JSON object`

### Requirement: Read tools
The gateway SHALL run tool calls of the model through the given read tools and call the model again, up to a round
limit.

#### Scenario: Tool call
- **WHEN** the model asks for `read_file` with `{"path":"a.txt"}` and then answers JSON
- **THEN** the tool receives the arguments, its output is sent back and the result holds the final JSON

#### Scenario: Round limit
- **WHEN** the model keeps asking for tools beyond the limit
- **THEN** the call fails with `tool round limit reached`

#### Scenario: Unknown tool
- **WHEN** the model asks for a tool that was not offered
- **THEN** the model receives an error text for that call and the gateway continues

### Requirement: Token and cost per call
The result SHALL contain the tokens of all rounds and the estimated cost in USD.

#### Scenario: Cost
- **WHEN** a call used 1,000 input and 500 output tokens at 2.0 and 8.0 USD per million
- **THEN** the cost is 0.006 USD

#### Scenario: No price
- **WHEN** the model has no price
- **THEN** the cost is unknown (not 0)

### Requirement: API key from the environment or the credential store
The key SHALL come from the environment variable named in `models.json`, else from the YADE key store (DPAPI-protected file)
(target `yade/<variable>`), and SHALL NOT appear in any message, result, file or output.

#### Scenario: Missing key
- **WHEN** the variable is not set and no credential store is available
- **THEN** the call fails with `environment variable YADE_API_KEY is not set`

#### Scenario: Stored key
- **WHEN** the variable is not set and the credential store holds a key
- **THEN** the stored key is used; with neither, the call fails with
  `environment variable YADE_API_KEY is not set and no key is stored; run 'yade models key set'`

#### Scenario: Endpoint error
- **WHEN** the endpoint answers 401
- **THEN** the call fails with `model endpoint answered 401` and the key is in no message

### Requirement: Models command
`yade models list` SHALL print one line per model: `id  max input  max output  price`.

#### Scenario: List
- **WHEN** the endpoint lists `model-a` (1,000,000 in, 128,000 out) with price 1.0 and 4.0, and `model-b` without price
- **THEN** the output is
  `model-a  1000000  128000  1.00/4.00 USD per 1M` and `model-b  -  -  no price`, exit code 0

#### Scenario: Missing settings
- **WHEN** `models.json` does not exist
- **THEN** the output is `error: settings file not found: <file>` and the exit code is 1

### Requirement: Key commands
`yade models key set` SHALL read the key from standard input and store it in the YADE key store (DPAPI-protected file);
`yade models key clear` SHALL remove it. Neither SHALL print the key.

#### Scenario: Set and clear
- **WHEN** `yade models key set` reads `secret-key`, then `yade models key clear` runs twice
- **THEN** the outputs are `Key stored.`, `Key removed.` and `No key was stored.`, exit code 0 each

#### Scenario: Nothing to store
- **WHEN** standard input is empty, or the credential store is not available (not Windows)
- **THEN** the output is `error: no key on standard input` or
  `error: the credential store is only available on Windows`, exit code 1

### Requirement: GitHub Copilot models
When switched on, YADE SHALL offer the models of the user's GitHub Copilot license as `copilot/<id>` and SHALL send
calls of these models to GitHub Copilot, all others to the endpoint.

#### Scenario: Routing
- **WHEN** a gateway with a Copilot backend runs `copilot/model-c` and then `model-a`
- **THEN** the backend gets the first call and the endpoint the second

#### Scenario: Catalog
- **WHEN** the endpoint lists `model-a` and Copilot `copilot/model-c`
- **THEN** the catalog has both and `model-a` keeps its price

### Requirement: Switch
`yade models copilot on|off` SHALL set only the `copilot` key of the model settings file.

#### Scenario: On and off
- **WHEN** `yade models copilot on` and then `off` run on a settings file with prices
- **THEN** the setting is true, then false, and the prices are unchanged

### Requirement: Restricted sessions
A Copilot call SHALL offer only YADE's read tools and SHALL refuse every other permission.

#### Scenario: Shell request
- **WHEN** the Copilot runtime asks for a shell, write or URL permission during a call
- **THEN** it is rejected

### Requirement: Model names across providers
YADE SHALL resolve a model id of one provider to the same model of another provider by its name, and SHALL prefer
GitHub Copilot when both offer it.

#### Scenario: Trained with Copilot, run on the endpoint
- **WHEN** a rule has `model: copilot/claude-sonnet-5.5` and only the endpoint with `azure_ai/claude-sonnet-5-5` is set up
- **THEN** the rule runs with `azure_ai/claude-sonnet-5-5`

#### Scenario: Both providers
- **WHEN** both offer the model and the rule names the endpoint id
- **THEN** the call goes to `copilot/claude-sonnet-5.5`

### Requirement: Model source in setup
`yade setup` SHALL ask whether the models come from the endpoint, from GitHub Copilot or from both.

#### Scenario: Copilot only
- **WHEN** the user answers 2
- **THEN** the settings have Copilot on and no endpoint, the prices stay, and no API key is asked

### Requirement: Copilot errors are reported, not thrown
Errors of the GitHub Copilot runtime SHALL be reported like other model errors, and a missing sign-in SHALL be
explained with how to sign in.

#### Scenario: Not signed in
- **WHEN** `yade setup` checks the models with GitHub Copilot as source and no user is signed in
- **THEN** it prints that the user is not signed in to GitHub Copilot and how to sign in, without a stack trace

### Requirement: GitHub Copilot sign-in
YADE SHALL sign the user in to GitHub Copilot itself with a one-time code in the browser, in `yade setup` when Copilot
is a model source and nobody is signed in, and with `yade models copilot login` at any time.

#### Scenario: Setup without sign-in
- **WHEN** `yade setup` checks the models with GitHub Copilot as source and nobody is signed in
- **THEN** it offers the sign-in, shows the page and the code, and lists the Copilot models after the confirmation

#### Scenario: Login without settings
- **WHEN** `yade models copilot login` runs before `yade setup`
- **THEN** it says to run `yade setup` first and exits with 1

### Requirement: Endpoint first, Copilot as the fallback
With both model sources on, YADE SHALL run a rule's model on the endpoint when the endpoint offers a model of the same
name, and SHALL ask the same model through GitHub Copilot only when the endpoint call fails. A wrong or invalid answer
SHALL NOT be retried through Copilot.

#### Scenario: Rule released with a Copilot model
- **WHEN** both sources are on, the rule's model is `copilot/claude-sonnet-5.5` and the endpoint offers
  `azure_ai/claude-sonnet-5-5`
- **THEN** the rule runs on `azure_ai/claude-sonnet-5-5`

#### Scenario: Endpoint budget used up
- **WHEN** the endpoint answers a call with an error status (for example 422, budget exceeded)
- **THEN** the same model is asked through GitHub Copilot and its answer counts

#### Scenario: Invalid answer
- **WHEN** the endpoint answers with text that is not a JSON object
- **THEN** the call fails as before and GitHub Copilot is not asked

#### Scenario: Model only Copilot offers
- **WHEN** only GitHub Copilot offers the rule's model
- **THEN** the rule runs on GitHub Copilot

### Requirement: Model access is optional
YADE SHALL work without model access. Model access SHALL exist when the endpoint is switched on and has an API key, or when GitHub
Copilot is switched on and a sign-in is known. All clients SHALL use the same answer from the application layer, computed without a
network call. Nothing that needs a model SHALL start without it.

#### Scenario: Neither key nor Copilot
- **WHEN** no API key is stored or set in the environment and GitHub Copilot is switched off
- **THEN** YADE says there is no model access and starts no review, measurement or classification

#### Scenario: One source is enough
- **WHEN** both sources are switched on, the API key is missing and GitHub Copilot is signed in
- **THEN** model access exists

#### Scenario: Endpoint does not answer
- **WHEN** endpoint and API key are set and the endpoint cannot be reached
- **THEN** model access exists and the call reports the error

#### Scenario: Model command without access
- **WHEN** `yade gym measure`, `yade review run` or `yade review pipeline` runs without model access
- **THEN** it fails before any model call and before the code is fetched, and says how to set up access
