## ADDED Requirements

### Requirement: Projects without an API key
YAAR Web SHALL accept a project without endpoint or API key. For such a project it SHALL show no action that starts a review or a
measurement, and SHALL say "No model access: reviews and training are off." Project and server admins SHALL get a link to the
project settings, others the text "Ask a project admin." Findings and reports SHALL stay usable.

#### Scenario: Admin opens Train
- **WHEN** a project admin opens Train of a project without an API key
- **THEN** the rules are listed without "Measure", with the link to the project settings

#### Scenario: Form sent by hand
- **WHEN** the form "measure" or "Review selected" is sent for a project without an API key
- **THEN** the server refuses it and queues no job

#### Scenario: Webhook
- **WHEN** Azure DevOps calls the webhook of a project without an API key with the right secret
- **THEN** the answer is a success that names the missing model access and no review is queued

#### Scenario: Other project
- **WHEN** one project has no API key and another one has
- **THEN** only the first one loses the actions
