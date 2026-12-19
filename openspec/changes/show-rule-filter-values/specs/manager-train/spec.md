## ADDED Requirements

### Requirement: Filters show their value
The filters in the header of the rules table SHALL always show what is chosen, "All" at first, and SHALL keep it over a refresh.

#### Scenario: Open the rules
- **WHEN** the page Rules has loaded
- **THEN** Category, Status and Level show "All"

#### Scenario: Refresh with a filter
- **WHEN** Status is "released" and the page loads again
- **THEN** Status still shows "released" and only released rules are listed
