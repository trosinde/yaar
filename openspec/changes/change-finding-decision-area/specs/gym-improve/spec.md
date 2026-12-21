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

### Requirement: Rule from linked documentation
When a feedback comment links architecture documentation, the skill SHALL compare it with the rule and SHALL propose what follows as
a diff of the rule text, each change with the page and section it comes from. It SHALL propose the page as an entry in `sources`
of the rule. When the page contradicts the rule or the comment, it SHALL show both and ask. It SHALL edit only after the user agreed.

#### Scenario: Exception in the documentation
- **WHEN** DEMO-001 reported a place wrongly, and the linked page allows it in its section "Exceptions"
- **THEN** the proposal adds this exception to "Do not flag", names page and section, and adds the page to `sources`

#### Scenario: Documentation demands more
- **WHEN** a missed problem links a page with a demand the rule does not check
- **THEN** the proposal adds the demand to "Fail when", and after the user agreed the rule is measured again

#### Scenario: Contradiction
- **WHEN** the page forbids what the comment calls correct
- **THEN** the skill shows both statements and asks the user, without a proposal of its own choice

### Requirement: Measuring without the comment
A gym measurement SHALL NOT give the model the comment of a test case nor what stands behind its links.

#### Scenario: Case with a comment
- **WHEN** a case with the comment "The caller logs it." is measured
- **THEN** the prompt holds the rule and the code, but not the comment
