## MODIFIED Requirements

### Requirement: One call per rule with forced JSON
The gateway SHALL send one request with forced JSON and return the JSON object of the answer. It SHALL accept an answer with exactly
one JSON object in surrounding text, and SHALL ask the model once more for the object alone when there is none or more than one. It SHALL NOT
ask again when the answer was cut off or filtered. The error SHALL name the reason and SHALL NOT contain the text of the answer.

#### Scenario: Plain JSON
- **WHEN** the model answers `{"findings":[]}`
- **THEN** the result holds that object

#### Scenario: Fenced JSON
- **WHEN** the model answers the object inside a markdown code fence
- **THEN** the fence is removed and the result holds the object

#### Scenario: Text around the object
- **WHEN** the model answers `I checked the files. {"findings":[]}`
- **THEN** the result holds that object and no second request is sent

#### Scenario: Corrected answer
- **WHEN** the model answers text without a JSON object and then, asked once more, `{"findings":[]}`
- **THEN** the result holds that object with the tokens of both requests

#### Scenario: No JSON
- **WHEN** the model answers 17 characters of text without a JSON object, also when asked once more
- **THEN** the call fails with `model model-a did not return a JSON object (17 characters of text, finish reason stop)`

#### Scenario: Cut off
- **WHEN** the answer ends with finish reason `length` at 16000 output tokens
- **THEN** the call fails with `model model-a did not return a JSON object (cut off at 16000 output tokens)` without a second request

### Requirement: Read tools
The gateway SHALL run tool calls of the model through the given read tools and call the model again, up to a round
limit. At the limit it SHALL ask the model once, without tools, to answer with what it has read, and SHALL mark the result.

#### Scenario: Tool call
- **WHEN** the model asks for `read_file` with `{"path":"a.txt"}` and then answers JSON
- **THEN** the tool receives the arguments, its output is sent back and the result holds the final JSON

#### Scenario: Round limit
- **WHEN** the model has used all rounds and answers the final request with JSON
- **THEN** the result holds that JSON and is marked as answered at the limit

#### Scenario: Tool call after the limit
- **WHEN** the model asks for a tool in answer to the final request
- **THEN** the call fails with `tool round limit reached`

#### Scenario: Unknown tool
- **WHEN** the model asks for a tool that was not offered
- **THEN** the model receives an error text for that call and the gateway continues

### Requirement: Token and cost per call
The result SHALL contain the tokens of all rounds and the estimated cost in USD. A call that
fails after the model answered SHALL report them too.

#### Scenario: Cost
- **WHEN** a call used 1,000 input and 500 output tokens at 2.0 and 8.0 USD per million
- **THEN** the cost is 0.006 USD

#### Scenario: No price
- **WHEN** the model has no price
- **THEN** the cost is unknown (not 0)

#### Scenario: Failed call
- **WHEN** a call used 1,000 input and 500 output tokens at 2.0 and 8.0 USD per million and its answer is unusable
- **THEN** the error carries these tokens and the cost of 0.006 USD
