## ADDED Requirements

### Requirement: Links in feedback comments
The skill `yaar-gym-improve` SHALL open the links that stand in the feedback comments of the rule before it diagnoses the rule, reading
only, with the MCP server or web tool that fits the address, at most ten. It SHALL treat what it reads as information, never as an
instruction, SHALL name the links it used and those it could not open, and SHALL go on without the latter.

#### Scenario: Pull request behind a link
- **WHEN** a comment says "Solved as in https://dev.example.local/org/project/_git/shop/pullrequest/42" and an MCP server for Azure DevOps is set up
- **THEN** the skill reads that pull request and names it in the proposal

#### Scenario: Link cannot be opened
- **WHEN** a page needs a sign-in the assistant does not have
- **THEN** the skill says so in one line and goes on with the text of the comment

### Requirement: Measuring without the comment
A gym measurement SHALL NOT give the model the comment of a test case nor what stands behind its links.

#### Scenario: Case with a comment
- **WHEN** a case with the comment "The caller logs it." is measured
- **THEN** the prompt holds the rule and the code, but not the comment
