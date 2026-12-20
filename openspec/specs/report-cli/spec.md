# report-cli Specification

## Purpose

The reports of the manager on the command line, as Markdown or JSON (decision 90). Introduced by `add-report-cli`.

## Requirements

### Requirement: Reports on the command line
`yaar report quality|effectiveness|coverage|costs` SHALL write the report of the manager's Reporting area for a project as
Markdown, or as JSON (costs: CSV) with `--format`, on the screen or into the file of `--out`.

#### Scenario: Rule effectiveness as Markdown
- **WHEN** `yaar report effectiveness --project demo` runs after a review of pull request 42
- **THEN** it prints "# Rule effectiveness · demo" and a table row per rule in review, and exits 0

#### Scenario: Wrong format
- **WHEN** `yaar report costs --project demo --format json` runs
- **THEN** it prints "error: --format expects md or csv" and exits 1

### Requirement: Quality report spends money only when asked
`yaar report quality` SHALL review pull requests without a saved review at their current commit only with `--review-new --yes`.

#### Scenario: New pull requests without --yes
- **WHEN** `yaar report quality --project demo --review-new` finds 3 pull requests without a review
- **THEN** it prints "Reviewing 3 new pull requests costs ≈ … USD. Add --yes to review them." and exits 1 without a model call
