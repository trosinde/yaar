# Proposal: add-review-results-sync

**Status: planned** (owner, 2026-12-21; decision 125). Slot: 16i, after 16h `add-review-transfer`. Not to be built before
the owner says so.

## Why
With `add-review-transfer` review results travel as a file, by hand. In a team the owner wants more: everyone keeps the
manager for training (gym, OpenCode, rule work need the data on the own computer), but the reviews are shared without
sending files and without paying twice. A person who works alone needs none of this; the manager alone stays enough.

Posting must stay under the own name: in YAAR Web every comment goes out under the technical user of the project, and
personal Azure DevOps tokens on the server are what the owner does not want ("Token-Zoo"). So the server only stores the
results; the manager posts with the person's own sign-in, as today.

## What Changes
- **YAAR Web gets an API for review results** of a project: upload one review, list what is there, download what is
  missing. Same content and format as the file of `add-review-transfer` (`yaar-reviews/1`, one review per entry).
- **Results key per project.** A project admin creates it under Admin › Settings, card "Review results"; it is shown once,
  like the webhook secret, and can be replaced. It allows only upload and download of this project's review results –
  no review, no decision, no posting, no settings. Not to be mixed up with the API key of the model.
- **Manager: "YAAR server" in the project settings** – address of YAAR Web, project name there, and the results key (in
  the credential store, never in `projects.json`). Without it nothing changes.
- **Push after every review.** The manager sends each new review in the background. When the server cannot be reached it
  stays in an outbox and goes with the next refresh – like the decisions today.
- **Pull on refresh.** Opening or refreshing the open pull requests asks the server what it has that is new or newer than
  here and takes it with the rules of the import: new and newer become the latest review, older goes into the history,
  same is left. Pulled reviews are marked imported and cost nothing here (decision 124). Reviews of YAAR Web itself
  (schedule, webhook) come the same way.
- **Unchanged:** posting from the manager under the own Azure DevOps sign-in; decisions shared through `triage/` on
  `yaar-stats` with the person's name (decisions 85, 106); the check of the pull request's threads before posting, so
  nothing is posted twice; the rule repository never gets code (decision 37).
- **Settings export: one check box "Include keys"** instead of "Include API key": API key and results keys travel together,
  then with password and 24 hours (decision 123). Without the box neither key travels.

## Not in this change
- Posting by the server in a person's name, personal tokens on the server, Single Sign-On (`add-web-sso` stays kept back).
- Decisions through the server: they stay on `yaar-stats`, so there is one way to share them.
- Renaming "YAAR Web" (the name fits less now that it is also the shared store) – an open question for the owner.
- Sync of gym results, cases or rules: those go through the rule repository as today.

## Impact
- `Yaar.Application`: `ReviewResultsClient` (push, outbox, pull) on top of `ReviewTransferService`; settings transfer with
  the results keys.
- `Yaar.Web`: endpoints `/api/projects/{name}/reviews` (list, upload, download), results key stored protected like the
  webhook secret, card "Review results" with "New results key".
- Manager: project settings "YAAR server", status line on Open pull requests ("Shared with YAAR server · 2 waiting").
- Command line: `yaar review sync --project <name>`.
- Manual chapters 3, 5, 8, 15 and 16; README; decision 125; roadmap row 16i.
