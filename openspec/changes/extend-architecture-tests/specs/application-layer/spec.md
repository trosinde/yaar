## ADDED Requirements

### Requirement: Shared data belongs to the application layer
Clients SHALL read rules, rule settings, saved reviews, gym results and the repository cache only through `Yaar.Application`, and SHALL write
only files of their own: exports a person asks for, the window's state, the server's certificate. A test in every pull
request SHALL check both.

#### Scenario: A page reads the rules itself
- **WHEN** a page of the manager calls `RuleLoader.Load`
- **THEN** the architecture test fails and names the file and the line
