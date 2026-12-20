## ADDED Requirements

### Requirement: One answer to "reviewed already?"
Whether a saved review is of the current commit of a pull request, and whether automatic work is due, SHALL be answered in one place of
`Yaar.Application` for the manager, the command line and YAAR Web. A test in every pull request SHALL check that no other place compares the
commits.

#### Scenario: A page compares the commits itself
- **WHEN** a page of YAAR Web compares the commit of a saved review with the one of the pull request
- **THEN** the architecture test fails and names the file and the line
