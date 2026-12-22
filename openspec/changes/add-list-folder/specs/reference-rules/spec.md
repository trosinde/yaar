## ADDED Requirements

### Requirement: Listing is part of the checked context
The reference set SHALL have a rule that lists a folder and a case whose document has a name the rule does not contain. The build SHALL fail when
the listing does not name the document or the document cannot be read.

#### Scenario: Document with an unknown name
- **WHEN** the case runs through the real review with the stand-in for the model
- **THEN** `list_folder` returns the name of the document and `read_file` its text
