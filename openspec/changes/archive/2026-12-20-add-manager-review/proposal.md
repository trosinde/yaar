# Proposal: add-manager-review

## Why
Phase 3 of the YAAR Manager (decision 51: after training). Reviews of open pull requests run today through the
command line and the skills; going through findings means reading tables and typing numbers. The manager makes the
daily review fast: one page with what waits, one run with the filters of last time, and a queue that goes through all
findings with one key per decision. Source: UI design boards "Work · To do", "Open pull requests", "Run review",
"Last run" and "Going through findings", and the project document "YAAR – Fat Client «YAAR Manager»".

## What Changes
- **To do**: findings waiting for a decision ("Go through <n> findings"), "Run review now" with the last filters,
  pull requests with undecided findings, rules waiting in training (release, improve, measure), running jobs.
- **Open pull requests**: pull requests into the target branch with their last review, findings, decisions and
  whether they changed since; filters, selection and "Review selected".
- **Run review**: category, status (observe and released, released only, observe only), pull requests (all open or
  selected), skip unchanged ones, most model calls, progress per pull request, cancel. Nothing is posted.
- **Last run**: the overview matrix of `yaar review overview` per category with notes, "Open as page", "Go through all".
- **Going through findings**: one finding at a time with its code, the comment as it will be posted, and
  "Post" (P), "Wrong" (F), "Skip" (S), "Back" (K), an optional reason; most severe first over all pull requests.
  Wrong findings become good test cases (as `yaar review false-positive`) and offer "Measure <rule> again now";
  "Report a missed problem" adds a bad case. Posting checks that the pull request did not change (as `review apply`).
- **Triage decisions** are stored per pull request next to the saved review (`Yaar.Application`), so the queue only
  shows undecided findings and reporting (phase 5) can count them. No code or finding text leaves the computer.
- Docs: decision 53 (triage decisions), roadmap, manual chapter of the manager.

## Capabilities

### New Capabilities
- `manager-review`: review pages, finding queue and triage decisions in the manager.

### Modified Capabilities
_None._ The command line keeps its behaviour; `review apply` and `review false-positive` are used as they are.

## Impact
- Code: `src/Yaar.Application` (new `TriageStore`, `ReviewWorkflow`), `src/Yaar.Manager.Core`, `src/Yaar.Manager`.
- Tests: end-to-end with a local git repository, a fake Azure DevOps and a fake model endpoint (as the CLI tests).
