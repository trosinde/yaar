## ADDED Requirements

### Requirement: Group by team
With teams in `reporting.teams` of `yade.json` the quality report SHALL offer "Group by" path or team and the review coverage SHALL
name the team of each finding; a file SHALL belong to the team with the longest matching path. Nothing SHALL be grouped by person.

#### Scenario: Findings by team
- **WHEN** the teams are "Weighing: src/Weighing/" and "Tare: src/Weighing/Tare/" and a finding is in `src/Weighing/Tare/Drift.cs`
- **THEN** "Group by team" counts it for Tare, and a finding in `src/Lims/Upload.cs` for "no team"

#### Scenario: Teams typed in the settings
- **WHEN** Settings › Projects gets "Weighing: src/Weighing, \src\Tare\" in Teams in the reports and is saved
- **THEN** `yade.json` has `reporting.teams` with the paths "src/Weighing/" and "src/Tare/"

#### Scenario: Wrong line
- **WHEN** the teams text has the line "Weighing src/Weighing/"
- **THEN** nothing is saved and the settings say "write one team per line as name: path, path"
