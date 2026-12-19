## ADDED Requirements

### Requirement: Every project setting in the project settings
The project settings SHALL show and save every key of `yade.json` that YADE reads, SHALL keep keys they do not show,
and SHALL refuse a value the reader rejects without changing the file.

#### Scenario: Gym models
- **WHEN** the user ticks two models under "Gym models" and saves
- **THEN** `yade.json` lists them under `gym.models`, is committed, and the gym uses them

#### Scenario: Wrong page address
- **WHEN** the wiki page address has no `{id}`
- **THEN** nothing is saved and the message names the problem

### Requirement: Wiki link after publishing
"Update wiki" SHALL set the link template also when the code wiki publishes a parent folder, and findings saved before
the link existed SHALL carry it when they are shown and posted.

#### Scenario: Whole repository as wiki
- **WHEN** the code wiki of the rule repository is mapped to `/` and the pages are in `wiki/`
- **THEN** the link template is `<wiki>?pagePath=/wiki/{category}/{id}`

### Requirement: Name of the key variable
Settings › Model sources and key SHALL show and save the name of the API key's environment variable (`apiKeyEnv` in
`models.json`) and SHALL refuse a name that is not a valid variable name without changing the file.

#### Scenario: Team variable
- **WHEN** the user enters `TEAM_LLM_KEY` and saves
- **THEN** `models.json` has `"apiKeyEnv": "TEAM_LLM_KEY"`, the endpoint is unchanged, and the key is read from that variable

#### Scenario: Invalid name
- **WHEN** the user enters `1BAD-NAME` and saves
- **THEN** the file keeps the previous name and the message names the problem
