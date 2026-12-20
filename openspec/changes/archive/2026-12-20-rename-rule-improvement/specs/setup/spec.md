## ADDED Requirements

### Requirement: Renamed skills are removed
`yaar setup` SHALL remove skill folders of earlier versions that were renamed.

#### Scenario: Old rule development skill
- **WHEN** `~/.agents/skills/yaar-develop` exists and `yaar setup` runs
- **THEN** the folder is removed, `yaar-improve` is installed and the output names `yaar-develop`
