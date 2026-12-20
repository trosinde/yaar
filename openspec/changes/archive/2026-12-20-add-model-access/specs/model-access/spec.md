## ADDED Requirements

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
The key SHALL come from the environment variable named in `models.json`, else from the YAAR key store (DPAPI-protected file)
(target `yaar/<variable>`), and SHALL NOT appear in any message, result, file or output.

#### Scenario: Missing key
- **WHEN** the variable is not set and no credential store is available
- **THEN** the call fails with `environment variable YAAR_API_KEY is not set`

#### Scenario: Stored key
- **WHEN** the variable is not set and the credential store holds a key
- **THEN** the stored key is used; with neither, the call fails with
  `environment variable YAAR_API_KEY is not set and no key is stored; run 'yaar models key set'`

#### Scenario: Endpoint error
- **WHEN** the endpoint answers 401
- **THEN** the call fails with `model endpoint answered 401` and the key is in no message

### Requirement: Models command
`yaar models list` SHALL print one line per model: `id  max input  max output  price`.

#### Scenario: List
- **WHEN** the endpoint lists `model-a` (1,000,000 in, 128,000 out) with price 1.0 and 4.0, and `model-b` without price
- **THEN** the output is
  `model-a  1000000  128000  1.00/4.00 USD per 1M` and `model-b  -  -  no price`, exit code 0

#### Scenario: Missing settings
- **WHEN** `models.json` does not exist
- **THEN** the output is `error: settings file not found: <file>` and the exit code is 1

### Requirement: Key commands
`yaar models key set` SHALL read the key from standard input and store it in the YAAR key store (DPAPI-protected file);
`yaar models key clear` SHALL remove it. Neither SHALL print the key.

#### Scenario: Set and clear
- **WHEN** `yaar models key set` reads `secret-key`, then `yaar models key clear` runs twice
- **THEN** the outputs are `Key stored.`, `Key removed.` and `No key was stored.`, exit code 0 each

#### Scenario: Nothing to store
- **WHEN** standard input is empty, or the credential store is not available (not Windows)
- **THEN** the output is `error: no key on standard input` or
  `error: the credential store is only available on Windows`, exit code 1
