## ADDED Requirements

### Requirement: Comment on a false positive
"Wrong (false positive)" SHALL ask why the finding is wrong and SHALL store the comment with the finding as a good case in the rule
repository. The manager SHALL bring it to the rule branch in the background and SHALL say how that ended. The name of the person
SHALL NOT be stored.

#### Scenario: Wrong with a comment
- **WHEN** the user clicks "Wrong", writes "The caller logs it." and saves
- **THEN** `evaluation/feedback/<rule>/` has a file with the finding and the comment, and the next finding is shown at once

#### Scenario: No comment
- **WHEN** the field is empty
- **THEN** "Save as false positive" is disabled

#### Scenario: Not published
- **WHEN** the rule folder has no remote or the push is refused
- **THEN** the page says why; the file stays in the rule folder and goes with the next one
