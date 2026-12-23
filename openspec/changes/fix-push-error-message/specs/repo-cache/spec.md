## ADDED Requirements

### Requirement: Git problems show the reason
A message about a refused or failed git command of the rule repository SHALL show the line of git's answer that gives the reason and SHALL
NOT show a git warning in its place.

#### Scenario: Warning before the refusal
- **WHEN** git prints "warning: … SECURITY WARNING …" and then "error: failed to push some refs" for a push
- **THEN** the message of the failed push shows the rejected ref ("! [rejected] … non-fast-forward")
