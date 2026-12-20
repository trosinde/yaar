# Design: change-model-access-optional

## Context

Checked in the code at `41f8283`: `MainViewModel.NeedsSetup` and `ManagerStatus.Compute` treat a missing `models.json` as "not set
up". `ModelSourceFormViewModel.IsComplete` blocks "Next" without a key. `ModelSettings.Load` refuses a file without endpoint and
without Copilot. The web client stores projects without endpoint or key already, but shows "Measure" and "Review selected" and fails
in the job.

## Goals / Non-Goals

**Goals**: YADE is usable without model access; no button leads into a missing key; one rule for all clients.

**Non-goals**: rights per user (`AreaEntry.Visible` stays for that), sharing review results between users, model access of OpenCode.

## Decisions

### D1: One state in the application layer
`ModelAccessState` with `Available`, `NotChosen`, `SwitchedOff`, `KeyMissing`, `SignInMissing`; only the first one allows model
calls. Computed from settings, key state and the known Copilot sign-in, without a network call. Clients ask only `IsAvailable` and
the reason. Alternative: each page checks its own – rejected, that is how the buttons and errors drifted apart.

### D2: Copilot counts when the sign-in is known
Asking the Copilot runtime needs a process start, too slow for each page. The result of the last sign-in or model check is
remembered in `manager.json`; when nothing is known, or the last answer was no, the manager asks once in the background at the start. Until the answer is there
the buttons are hidden. An error while asking leaves the last known answer. With endpoint and Copilot, one usable source is enough.

### D3: "None for now" is stored
`models.json` gets `"endpoint": { "enabled": false }` and `"copilot": { "enabled": false }`; URL, key variable, prices and a
stored key stay. So YADE does not ask again at every start, and a later choice needs no URL again. Broken files stay an error.

### D4: What is hidden
Hidden is what starts a model call of YADE, and what only makes sense with a measurement afterwards ("Improve in OpenCode", "Add
cases", "New rules"), although OpenCode has its own model access. Everything that works on stored results stays. "Release" stays when a
passed measurement is in the rule repository: level and severity are then chosen by hand. A next step that is hidden does not count
as waiting (To do, area numbers, tray).

### D5: Hidden, not greyed out
The owner wants the buttons gone, and decision 79 already says "hidden, not greyed out". So that nobody searches for them, Rules, Gym,
Open pull requests and To do show one line with the reason and the way to the settings; in YADE Web the link is for project and
server admins, everybody else reads "ask a project admin".

### D6: Changes take effect at once
Saving a source, clearing the key or signing in raises one event; pages follow without restart. Running jobs are not stopped.
A failing call (401, network) does not hide buttons: the message must stay where the user clicked.

### D7: The server decides in YADE Web
Review by hand, measurement, schedule and webhook check the state of the project when they enqueue. The webhook answers with
success and "no model access", so Azure DevOps does not switch the service hook off.

### D8: Command line
Choice `4  none for now` in `yade setup`. The check sits in
`YadeEnvironment.OpenModels`, which every command that needs a model calls before it fetches code or asks a model. The pipeline
check fails without access, it never passes silently.

## Risks / Trade-offs

- Without access a user sees only what others share: review results stay on the computer that made them (decision 37). In the manager
  that means rules, stored measurements, decisions and reports; in YADE Web also the findings of scheduled reviews.
- `add-shared-triage` changes the same pages. Merge it first.
