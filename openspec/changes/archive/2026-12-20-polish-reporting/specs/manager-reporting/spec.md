## ADDED Requirements

### Requirement: Report housekeeping
Rule effectiveness SHALL offer "Collect statistics now" and say how many usage records of this computer are not collected yet;
the checklist of an observe rule SHALL name comment threads that are still active; the quality report SHALL export an HTML page
next to the Markdown file.

#### Scenario: Records waiting
- **WHEN** 3 usage records of this computer are not in the branch `yaar-stats`
- **THEN** rule effectiveness says "3 usage records of this computer not collected yet", and "Collect statistics now" moves them

#### Scenario: Active threads
- **WHEN** comment threads were read and 2 threads of an observe rule are active
- **THEN** its checklist shows "2 threads still active · read them before you decide" and "ready for released" is unchanged

#### Scenario: HTML
- **WHEN** the quality report is exported
- **THEN** a Markdown file and an HTML page with "Quality report · demo" are written
