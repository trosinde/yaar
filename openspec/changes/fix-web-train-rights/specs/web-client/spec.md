## MODIFIED Requirements

### Requirement: Reviewers do not train
Reviewers SHALL have no Train and the server SHALL refuse its pages with "You have no access to this page.". The role in the chosen
project SHALL count, not a role in another one.

#### Scenario: Reviewer opens Train
- **WHEN** a reviewer opens `/train`
- **THEN** the page says "You have no access to this page."

#### Scenario: Admin of another project
- **WHEN** somebody who administers project A and is a reviewer in project B opens `/train` of project B
- **THEN** the page says "You have no access to this page." and the navigation has no Train
