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
- HTTPS only, the server's certificate (self-signed or signed by IT). The manager trusts what Windows trusts; there is no
  "ignore certificate" switch.
- No antiforgery (no browser), no cookies; rate limit per key so a wrong loop cannot fill the disk.

## D4 – Manager
- Project settings, section "YAAR server": address, project name there, results key (credential store, target
  `yaar-results:<project>`), "Test connection" (lists how many pull requests the server has).
- Push: after `ReviewStore.Save` of an own review, the review goes into an outbox folder `reviews-outbox/`; a background
  job sends it and removes it on success. Imported reviews are not pushed back.
- Pull: on opening and on refresh of Open pull requests, and in the scheduled run before it decides what to review – so
  nothing is reviewed that a colleague reviewed already. Only pull requests the list shows are compared.
- Status line: "Shared with YAAR server" or "2 reviews not shared yet: <reason>". Never a modal error.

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
