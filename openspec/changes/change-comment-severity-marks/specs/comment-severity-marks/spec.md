## ADDED Requirements

### Requirement: Coloured severity mark
A posted finding SHALL start with a coloured mark for its severity – 🔴 for critical, 🟠 for major, 🟡 for minor –
followed by a space and the bold `[<severity> | <level>] <rule id> <title>`; the severity word SHALL stay.

#### Scenario: Major finding
- **WHEN** a major finding of DEMO-001 at level L2 is posted
- **THEN** the comment starts with `🟠 **[major | L2] DEMO-001 No silent catch**`

#### Scenario: Critical finding
- **WHEN** a critical finding is posted
- **THEN** the comment starts with `🔴 **[critical | `
