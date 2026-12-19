# Proposal: fix-screenshots-merge

## Why

The job "Bring the screenshots to main" has failed on every merge (14 of 14), so README and manual show old pictures.
It dispatched CI on the bot branch and waited for the checks of the pull request. Checks of a dispatched run do not count
for a pull request: with both required checks green on the commit the pull request stayed blocked. Its own CI run is held by
GitHub until a person approves it, because the workflow's token made the pull request.

## What Changes

- The job uses the secret `SCREENSHOTS_TOKEN` of the owner when it exists; CI then starts by itself and the job merges.
- Without the secret the job ends with a warning that says what to do, instead of failing: approve the checks, merge.
- No dispatch of CI any more. Waiting and merging are in `build/merge-screenshots.sh`.

Not chosen: letting the workflow approve its own checks, or an exception for GitHub Actions in the branch protection. Both
would take the person out of a step that GitHub and the ruleset reserve for one.

## Impact

- Capability `user-manual`. `screenshots.yml`, `docs/development.md`, `docs/manual/images/README.md`.
- Docs: not affected – nothing changes for users of YADE.
