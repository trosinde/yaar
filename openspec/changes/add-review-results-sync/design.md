# Design: add-review-results-sync

## D1 – The server stores, the manager posts
The server is the shared store of review results only. Posting, decisions and training stay where they are: the manager
posts with the person's own sign-in (name in the pull request is right, no token on the server), decisions go to
`yaar-stats`. YAAR Web keeps posting under the project's technical user for its own reviews, as today.

## D2 – Results key
- One per project, random 32 bytes, shown once as `yaar_rk_<base64url>`, stored protected with `SecretBox` like the
  webhook secret; "New results key" replaces it and the old one stops at once. Audit log: created, replaced, every upload
  and download with the number of reviews (never content).
- Sent as `Authorization: Bearer <key>`. Checked in constant time. Wrong key: 401; key of another project: 404 (the name
  of a project is not confirmed to a wrong key).
- The key alone carries no person: uploads are recorded as "manager" with the time. Who reviewed is not needed for a
  result; who decided is on `yaar-stats`.

## D3 – API
- `GET /api/projects/{name}/reviews` – one line per pull request: repository, pull request, source commit, saved time.
  Small, so the manager can compare without downloading.
- `GET /api/projects/{name}/reviews/{repositoryKey}/{pr}` – the latest review with its history, as a `yaar-reviews/1` file.
- `PUT /api/projects/{name}/reviews` – one `yaar-reviews/1` file with one or more reviews; the server applies them with
  `ReviewTransferService` (same checks as the import: repository of the project, paths, commits, sizes, at most 200 MB).
  Answer: per pull request new, newer, same, older or not possible.
- HTTPS only; the key goes in the header, never in the address. The connection uses the same certificate as YAAR Web
  (self-signed at first, later signed by IT). A certificate Windows trusts is accepted as it is. A self-signed one is shown
  once at "Test connection" with its SHA-256 fingerprint; when the person confirms it, the manager keeps the fingerprint
  and accepts exactly this certificate from then on. When the server shows another certificate later (replaced, signed by
  IT), the manager stops syncing and asks again with the new fingerprint (owner, 2026-12-21). There is no "ignore
  certificate" switch.
- No antiforgery (no browser), no cookies; rate limit per key so a wrong loop cannot fill the disk.

## D4 – Manager
- Project settings, section "YAAR server": address, project name there, results key (credential store, target
  `yaar-results:<project>`), "Test connection" (lists how many pull requests the server has).
- Push: after `ReviewStore.Save` of an own review, the review goes into an outbox folder `reviews-outbox/`; a background
  job sends it and removes it on success. Imported reviews are not pushed back.
- Pull: on opening and on refresh of Open pull requests, and in the scheduled run before it decides what to review – so
  nothing is reviewed that a colleague reviewed already. Only pull requests the list shows are compared.
- Status line: "Shared with YAAR server" or "2 reviews not shared yet: <reason>". Never a modal error.
- Column "Shared" in Open pull requests and Last run, from the outbox and the last list call: **shared** (the server has
  this commit), **waiting** (in the outbox; tooltip: last try and reason), **from a colleague** (pulled, marked imported),
  **only here** (no server set, or a review from before the server was set). "Share now" on a row sends that review at
  once and shows the answer of the server (new, newer, same, older, not possible).
- Button "Sync" above Open pull requests (and on Last run): push the outbox, then list and pull – the same work the
  automatic sync does, by hand. It is a job of the job list with progress ("Fetching 3 of 12 reviews …") and can be
  stopped; the list updates when it is done. Next to the button: time of the last sync and what it did, or the reason it
  failed. The automatic sync on opening the list and before the scheduled run is the same job, so it is never invisible.
  A review "only here" can be shared by hand too – that is how reviews from before the setup reach the server.
- Setup assistant: optional step "Shared results" after the project step, with "Skip"; the same form as the project
  settings section. An import of the settings with "Include keys" fills it.

## D4a – Two reviews of the same pull request (owner, 2026-12-21: the youngest on the server counts)
- Another source commit: the review of the newer commit is the latest, the other goes into the history – as in the import.
- Same source commit, reviewed twice: on the server the review saved last replaces the latest one (the earlier one stays
  in the history). A manager that already has a review of this commit keeps its own – "same" is not fetched again – and
  takes the server's only after a newer commit. Different findings of two runs are no problem: decisions are matched by
  rule, file and line within 3 lines, not by the number of the finding (decision 97).
- The upload answers which case it was, so "Share now" can say "replaced the review on the server" or "server has a newer
  commit".

## D5 – Settings export
"Include API key" becomes "Include keys": the API key of the model and the results keys of all projects. Same rule as
decision 123: with keys a password and 24 hours, without keys neither. The address and project name of the server travel
always (they are no secret).

## D6 – Command line
`yaar review sync --project <name>` pushes the outbox and pulls what is new, for scripts and the task scheduler; prints
what it took.

## To check first
- Whether pulled reviews of YAAR Web match the manager's rule set closely enough to be useful when the rule repository
  branch differs (show the rules commit of a pulled review next to "imported").
- Size: reviews of a year of a busy repository; if the list call gets large, page it by saved time.
