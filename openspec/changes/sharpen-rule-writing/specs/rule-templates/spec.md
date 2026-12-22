## ADDED Requirements

### Requirement: Right tool and visible information before writing
The skill for new rules SHALL say, before it writes, whether an analyzer, an architecture test or a scanner decides the request
exactly, whether an existing rule covers it, and whether the model sees what the rule needs. The user SHALL decide.

#### Scenario: Better covered by an analyzer
- **WHEN** the user asks for a rule that forbids classes with more than five interfaces
- **THEN** the skill says that an analyzer fits better and why, and offers the part that needs judgement as a rule

#### Scenario: Information outside the change
- **WHEN** a rule compares with a file outside the change
- **THEN** the skill proposes the first way that works of: wider `applies_to`, `Context`, file named in `Instructions`, overview file

### Requirement: Template covers context
The rule template SHALL have the optional section `Context` and SHALL say what the model sees and how a rule makes it read a file.

#### Scenario: Updated template
- **WHEN** the template is written
- **THEN** it has `## Context` before `## Finding` and names `read_file` in the instructions
