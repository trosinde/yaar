# Proposal: align-settings-with-setup

## Why

Third owner test of the manager (19.12.2026): the settings feel cluttered and have nothing to do with the setup assistant.
The same things have other names there ("Model sources and key", "Models and prices", "Projects", "Assistant"), another
order and other forms, and the gym models appeared in the assistant only after the project was saved. Owner decision: take
the assistant as the basis, give every step of it a place in the settings, and put what the assistant does not ask for into
the detail view of that place, so that the two interlock.

## What Changes

- **Same five parts, same names, same order**: Model source, Models, Project, Gym models, OpenCode – steps of the assistant
  and the first five settings sections (group "Setup"). "Assistant" is now "OpenCode", which no longer clashes with "Setup
  assistant".
- **Same forms**: both show the same components on the same data, so typed values stay when the user changes between them.
- **Below a line, only in the settings**: key variable and "Clear key"; prices; all projects and the rule repository settings;
  minimum cases; own path of OpenCode.
- **State**: each of the five shows ✓ or ! with a short reason – in the side bar, in the section and in the steps of the
  assistant. The last model check is remembered until the model source changes.
- **Links both ways**: "More in Settings › …" in each step, "Open in the setup assistant" in each section.
- **Assistant**: always five steps. Endpoint and key are asked for on the first step, only when the source needs them. "Next"
  saves the project. The gym models are a step of their own and listed at once. An existing project is shown instead of an
  empty form. The steps are clickable once the ones before them have what they need.
- **Settings › Project** shows the form of the current project at once, without "Edit".
- Gym models and minimum cases left the rule repository settings; saving those no longer writes old models back.
- **Seen on the pictures of the last change**: cut ids, filters and buttons in the rules table, empty filters there, cut "Gate 1"
  in the gym and cut price headers.

## Impact

- Capabilities `manager-shell`, `manager-train` (deltas). Manager core and views, `tools/Screenshots`. Decision 71, which
  changes the places named in decisions 61, 62, 69 and 70. Manual chapters 02 to 07 and 11 to 13.
- Boards: "Setup", "Settings" of "4 · Night Ops · alle Screens".
- No change to files, command line or application layer; `manager.json` gets `LastModelCheck`.
