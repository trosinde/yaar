## ADDED Requirements

### Requirement: Renamed skills are removed
`yade setup` SHALL remove skill folders of earlier versions that were renamed.

#### Scenario: Old rule development skill
- **WHEN** `~/.agents/skills/yade-develop` exists and `yade setup` runs
- **THEN** the folder is removed, `yade-improve` is installed and the output names `yade-develop`
