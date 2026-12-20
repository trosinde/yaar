# rule-templates Specification

## Purpose

The rule templates of the rule repository, kept in the current rule format (decision 60). Introduced by `add-rule-templates`.

## Requirements

### Requirement: Rule template in the current format
YADE SHALL write the rule template in `templates/` from the current rule format, SHALL keep the text between the own
markers, and SHALL keep a hand-written template as a copy before it replaces it.

#### Scenario: Own text
- **WHEN** the template has text between `<!-- own -->` and `<!-- /own -->` and the format changed
- **THEN** the updated template has the new format and the same own text

#### Scenario: Hand-written template
- **WHEN** `templates/` holds one Markdown template without own markers
- **THEN** the update keeps its name, writes the old text to `<name>.previous.md` and says so

### Requirement: Category instructions
YADE SHALL add a section with the id prefix to `templates/categories.md` for every category of a rule that has none,
SHALL never change an existing section, and SHALL name the categories without instructions.

#### Scenario: New category
- **WHEN** a rule lives in a category without section
- **THEN** "Update template" adds `## <category>` with `- ID prefix: <prefix>` and the page names the category

### Requirement: New rules follow the templates
The skill for new rules SHALL read both files, choose the category by its instructions, take the next free id of its
prefix, write the rule as a draft in English and propose a new category instead of guessing.

#### Scenario: No fitting category
- **WHEN** no category's "Belongs here" fits
- **THEN** the skill proposes a new category with its id prefix and waits for the user's yes
