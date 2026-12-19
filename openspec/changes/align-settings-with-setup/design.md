# Design: align-settings-with-setup

## D1 One set of forms
`SettingsViewModel` owns the view models of the five parts (`ModelSourceFormViewModel`, `ModelCheckViewModel`,
`ProjectsSettingsViewModel.Form`, `GymModelSettingsViewModel`, `OpenCodeViewModel`); `SetupAssistantViewModel` gets the
settings and only adds the order, "Back", "Next" and "Done". Both exist once per window. The views are shared as well
(`ModelSourceFormView`, `ModelCheckView`, `ProjectFormView`, `GymModelsView`, `OpenCodeView`). A part cannot drift apart
between the two any more, and typed values stay. `StepTitles` is `SettingsViewModel.StepSections`; a test fixes it.

## D2 Who saves
The forms have no save button of their own: the settings put "Save" below the form, the assistant saves with "Next". "Next"
saves a project only when it is new or something was typed (the checks ask Azure DevOps), and the gym models only when the
choice changed. The card of the gym models keeps its button, because the gym page shows it as well.

## D3 Fresh data without losing typed values
Opening a section or a step reads the files again unless something was typed (`HasChanges`). Another project replaces a form
only when nothing was typed; "Add project" and "Edit" ask first.

## D4 State
`RefreshSteps` reads `models.json`, the key state and the folder of the current project, and takes the rest from the view
models. Required are the model source and the project; without them later steps stay closed. "Models" knows only what a check
said, so the result goes into `manager.json` and is dropped when the source changes; before a check there is no mark, not a
warning.

## D5 Models and minimum cases
The rule repository settings kept a copy of the models from the moment the form opened. They now take models and minimum
cases from the file when saving, so a choice made in between is not written back.

## D6 Drop-downs
An editable drop-down clears its text when its list goes away, and a two-way binding writes that back. The text is bound
before the list, so it is detached first, and refilling a branch list keeps the chosen branch.
