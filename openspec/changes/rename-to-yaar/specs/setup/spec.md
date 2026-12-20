# setup

## MODIFIED Requirements

### Requirement: Renamed skills are removed
`yaar setup` and the installer SHALL remove skill folders of earlier versions that were renamed: every folder `yade-*` with a
`SKILL.md`.

#### Scenario: Old rule development skill
- **WHEN** `~/.agents/skills/yade-develop` exists and `yaar setup` runs
- **THEN** the folder is removed, `yaar-improve` is installed and the output names `yade-develop`
