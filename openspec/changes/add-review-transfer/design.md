# Design: add-review-transfer

## File
- JSON, one file, extension `.yaar-reviews`, UTF-8, at most 200 MB. Head in clear: `format: "yaar-reviews/1"`,
  `exported` (UTC), YAAR version, project name, code repositories. Body: per pull request the latest `ReviewResult`
  with its save time and the history entries with theirs.
- Not encrypted and without expiry, unlike the settings file: no key, no token, no setting; the code quotes are what
  the recipient reads in the own clone. The export dialog says: "Contains code quotes and finding texts. Give it only
  to people with access to the code. Never put it into the rule repository."

## Export
- Source: `ReviewStore.Latest` and `ReviewStore.History` of the project's code repositories; triage files, usage outbox,
  gym runs and logs are never read.
- "Reviewed since" filters on the save time of the latest review; the history of a chosen pull request comes along.

## Import
- Every review is checked before it is shown: repository URL equal to a code repository of a project on this computer
  (else "not possible: repository not in a project here"), pull request a positive number, commits hexadecimal, paths
  without `..` and not rooted, text fields of bounded length. File names come only from `ReviewStore.PathOf` and
  `HistoryFolderOf`, never from the file.
- State per pull request against the local latest review:
  - **new** – no local review; ticked.
  - **same** – same source commit; not ticked, nothing to do.
  - **newer** – other source commit and saved later than the local one; ticked.
  - **older** – other source commit, saved earlier; not ticked; when ticked it goes into the history only, the local
    latest stays.
- History entries are added when their commit is missing locally; the limit of 20 per pull request stays.
- Written into a temporary folder first, then moved; on any error nothing changes. Blocked while a review or the
  scheduled run works on the project (same lock as the settings import).
- `ReviewResult.Imported = { Exported, Imported }`. A later own review of the same commit replaces it and drops the mark.

## Money
- Imported reviews are left out of the cost and the model calls of `ReportingService.Pulse` ("Today": what this computer
  spent); they count for the share of severe findings. The usage outbox is never written by the import. The cost per rule
  in quality and effectiveness stays the price of the rule's runs in the reviewed pull requests, as for own reviews.

## Manager
- `SettingsTransferView`: two cards with a section title each – "Settings" (as today) and "Review results" (project,
  repository, since, "Export review results…"; "Import review results…" opens the preview list like the settings
  import). Night Ops tokens, listed in the UI guideline; no new board needed.
- The review list shows "imported <date>" on imported reviews.

## Where the code is
- `ReviewTransferService` in `Yaar.Application` holds everything: file format, export, preview, import, and for YAAR Web
  keeping an upload under a token (`ReceiveAsync`, `Received`) and `ExportBytes` for a download. Clients only choose files
  and show rows (architecture tests: clients read no `ReviewStore` and write no files).
- `ReviewStore` gets `ToJson`/`FromJson`, `HistoryFileOf` and `TrimHistory`, so the service writes exactly what a review
  writes.

## YAAR Web
- Admin › Project settings gets a section "Review results" below the project fields, for project admins of the project
  and server admins; a reviewer gets 403 for the upload and the download.
- Import: upload of one `.yaar-reviews` file (at most 200 MB, streamed to a temporary file in the project folder, deleted
  afterwards), then the same preview list and checks as in the manager against the code repositories of this web
  project; written into the project's `reviews/` through `ProjectWorkspace`, blocked while a job of the project runs.
- Findings of imported reviews appear on Review and Findings at once; decisions stay in the database and on `triage/`
  as today. "Today" and Admin › Costs leave imported reviews out.
- Export: download of the project's review results (filter repository and since), same format.
- Who imported what is written to the audit log of the server (person, time, number of pull requests), never content.

## Open PR
- PR #168 `change-settings-export-without-key` changes the same view; rebase on it when it is merged first.
