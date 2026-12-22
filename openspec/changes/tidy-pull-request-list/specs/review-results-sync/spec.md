## ADDED Requirements

### Requirement: Sync state as an icon
"Open pull requests" SHALL show the sync state of a review as an icon: a cloud for shared, a cloud with an arrow for waiting, a person
for from a colleague, a laptop for only here. The words SHALL be the tooltip and the automation name, and SHALL order the column.
"Share now" SHALL stay a link with words.

#### Scenario: No server
- **WHEN** no YAAR server is set and pull request 42 was reviewed here
- **THEN** its row shows a laptop, and the tooltip says "Only here: on this computer, no YAAR server is set"

#### Scenario: Waiting
- **WHEN** an own review is not on the server yet
- **THEN** its row shows a cloud with an arrow and "Share now"
