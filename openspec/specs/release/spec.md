# release Specification

## Purpose

The release package and its installation: one setup for manager, command line and skills, and `yaar setup`. Introduced by `add-release`.

## Requirements

### Requirement: Setup
`yaar setup` SHALL install the skills for OpenCode and Copilot CLI, create the model settings and the first project
when they are missing, and keep existing settings.

#### Scenario: First setup
- **WHEN** setup runs with an endpoint URL, a project name, a repository URL and an existing rule folder as answers
- **THEN** `yaar-gym` and `yaar-review` are in the skill folder, the model settings name the endpoint and the project
  is saved

#### Scenario: Skipped steps
- **WHEN** every question is answered empty
- **THEN** only the skills are installed

#### Scenario: Second setup
- **WHEN** settings and a project exist
- **THEN** both are kept and reported as kept

### Requirement: Release package
A version tag SHALL produce a GitHub release with `yaar-<version>-win-x64.zip` (with `yaar.exe` and the skills), an
SBOM and checksums; a regular release SHALL be signed.

#### Scenario: Skills in the package
- **WHEN** the CLI is built
- **THEN** `skills/yaar-gym/SKILL.md` and `skills/yaar-review/SKILL.md` are next to `yaar.exe`
