# Proposal: add-review-transfer

**Status: built** (owner, 2026-12-21; decision 124). Both ways in YAAR Web are built (owner: symmetric), the main case is manager → web. Slot: 16h, next to the settings transfer.

## Why
Saved reviews stay on the computer that ran them (`reviews/`, decision 37: never code or finding text in the rule
repository). The owner reviewed many pull requests with rules in observe on one computer – about 150 USD of model calls.
The other people with the manager see only the decisions (`triage/` on `yaar-stats`), not the findings, and would pay
the same again to see them. The code itself reaches every computer by a pull; the review results need a way too.

## What Changes
- **Settings › Export and import gets a second card "Review results"**, visibly apart from "Settings" on the same page
  (owner, 2026-12-21: one place for everything that moves between computers).
  - **Export review results…**: a project, all its code repositories or one, optionally "reviewed since <date>". Writes
    one file `*.yaar-reviews` with the latest review of every pull request and its history (`reviews/history/`).
  - **Import review results…**: preview per pull request – new, newer, same, older, not possible – then import of the
    ticked ones. Nothing is removed; the import is written completely or not at all.
- **YAAR Web, Admin › Project settings › Review results** (project admins and server admins): **Import review
  results…** uploads the file of a manager into the project on the server – the main case (owner, 2026-12-21: reviewed
  with the manager, then imported into YAAR Web) – with the same preview and checks. **Export review results…** gives
  the reverse way, from the server to a manager. Reviewers get neither (decision 81: reviewers start no review).
- **An imported review counts like an own one** for the review list, findings, deciding and posting, the quality report
  and "Fixed before merge". The scheduled run does not review a pull request again when an imported review has its
  current source commit – that is the saving.
- **No cost twice.** An imported review is marked `imported` (time of export and of import) and keeps the time it was
  saved; it never goes to the usage outbox and never into "Today" (what this computer spent). Costs and performance read
  the records on `yaar-stats`, where the exporting computer already sent them; the cost per rule in quality and
  effectiveness stays the price of the rule's runs, as before.
- **Command line** for the same service: `yaar review export <file> --project <name> [--since <yyyy-MM-dd>]` (or
  `--repo <url>`) and `yaar review import <file> [--dry-run]`.

## Not in this change
- Review results in the rule repository or on `yaar-stats` – stays forbidden (decision 37); the file goes only to people
  who have the code anyway.
- Decisions (`*-triage.json`): they are shared through `triage/` on `yaar-stats` already (decisions 85, 106).
- Encryption or expiry: the file holds code quotes the recipients can read in their clone, no key and no token.

## Impact
- `ReviewTransferService` in `Yaar.Application`; `ReviewResult` gets optional `Imported` (older files stay readable).
- `ReviewStore`: write a review as latest only when it is newer than the local one; history as today.
- Reporting: `ReportingService.Pulse` ("Today") leaves imported reviews out of the money.
- Manager: second card on `SettingsTransferView`; command line `yaar review export|import`.
- YAAR Web: section "Review results" on `Admin/ProjectSettings.razor`, upload limit 200 MB, end-to-end test.
- Manual chapters 3 (another computer), 4 (window), 8 (review), 13 and 15 (command line), 16 (YAAR Web), README; decision 124.
