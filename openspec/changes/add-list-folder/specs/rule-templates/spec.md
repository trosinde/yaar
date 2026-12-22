## ADDED Requirements

### Requirement: Guidance names listing
The rule template and the skills that write or check rules SHALL say that the model lists a folder only when the rule names `list_folder`, that
a rule limits the number of folders, and that the model cannot search file contents or find callers.

#### Scenario: Documents with different names
- **WHEN** a rule needs a document next to the code whose name differs per folder
- **THEN** the skill proposes `list_folder` on the folder and `read_file` on the match, not a list of file names in `Context`
