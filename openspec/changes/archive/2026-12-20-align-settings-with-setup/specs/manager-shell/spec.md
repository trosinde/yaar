## ADDED Requirements

### Requirement: Settings follow the setup assistant
The first five settings sections SHALL be the steps of the setup assistant with the same names, order and forms: "Model
source", "Models", "Project", "Gym models", "OpenCode". A section MAY show more than the step, below a line. Each of the five
SHALL show whether it is done or what is missing, in the side bar, in the section and in the assistant. A step SHALL lead to its
section and a section to its step, and typed values SHALL stay on the way.

#### Scenario: From the assistant to the details
- **WHEN** the user types an endpoint on "Model source" and clicks "More in Settings › Model source"
- **THEN** the section shows the same form with the typed endpoint, and below the line the key variable and "Clear key"

#### Scenario: Something is missing
- **WHEN** an endpoint is set and no API key is stored or set in the environment
- **THEN** "Model source" has a "!" in the side bar and says "No API key yet"

#### Scenario: Last model check
- **WHEN** a model check found models and the manager starts again
- **THEN** "Models" shows "✓" with the numbers of that check, until the model source changes

### Requirement: Setup assistant with five steps
When no model settings or no project exist, the manager SHALL open the setup assistant. It SHALL save each step with "Next", ask
for endpoint and key only when the model source needs them, and open "To do" with "Done". It SHALL NOT install assistant skills
or change the PATH. This replaces the four steps of the requirement "Setup assistant".

#### Scenario: Copilot only
- **WHEN** the user chooses "GitHub Copilot" as model source
- **THEN** endpoint and key are not shown and "Next" opens "Models"

#### Scenario: Project check fails
- **WHEN** the user clicks "Next" on "Project" and the rule folder does not exist
- **THEN** the step stays open, says what is wrong, and nothing is saved

#### Scenario: Gym models
- **WHEN** the project is saved
- **THEN** "Gym models" lists the models cheapest first with those of `yaar.json` ticked, and "Next" saves a changed choice

#### Scenario: Order of the steps
- **WHEN** no project exists
- **THEN** "Gym models" and "OpenCode" cannot be opened; the steps before them can

#### Scenario: Project unchanged
- **WHEN** the assistant is opened again with a project and the user clicks "Next" on "Project"
- **THEN** the next step opens without checking and saving the project again

### Requirement: Project section
Settings › Project SHALL show all projects and the form of the current one without a further click, and below it the rule
repository settings. Another form SHALL replace typed values only after a question. Saving the rule repository settings SHALL keep
the gym models, the default model and the minimum cases that are in `yaar.json` at that moment.

#### Scenario: Models changed meanwhile
- **WHEN** the project form is open, the gym models are changed elsewhere and the rule repository settings are saved
- **THEN** `yaar.json` keeps the new gym models
