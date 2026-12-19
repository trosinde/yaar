#!/usr/bin/env bash
# Waits for CI on the pull request of bot/screenshots and squash-merges it (workflow "Screenshots", job "main").
# Usage: merge-screenshots.sh <pull request number>    Needs GH_TOKEN and GITHUB_REPOSITORY.
#
# Only CI that the pull request itself started counts for the branch protection; a dispatched run never does. GitHub
# holds that CI when the workflow's own token made the pull request, until a person approves it. Then this script says
# what to do and ends well: the pictures are ready, and approving is for the owner. Made with the owner's token (secret
# SCREENSHOTS_TOKEN), CI starts by itself and nothing is left to do.
set -euo pipefail

number=$1
pause=${PAUSE:-20}
url="https://github.com/$GITHUB_REPOSITORY/pull/$number"

ci_run() { # "<id> <status> <conclusion>" of the newest CI run the pull request started for commit $1, or nothing
  gh api "repos/$GITHUB_REPOSITORY/actions/workflows/ci.yml/runs?event=pull_request&head_sha=$1" \
    --jq '.workflow_runs[0] // empty | "\(.id) \(.status) \(.conclusion)"'
}

wait_for_ci() { # prints the conclusion for commit $1; "missing" after 10 tries without a run, "timeout" after 120
  local id status conclusion try
  for ((try = 1; try <= 120; try++)); do
    read -r id status conclusion <<< "$(ci_run "$1")" || true
    if [ "$status" = completed ]; then
      echo "$conclusion"
      return
    fi
    if [ -z "$id" ] && [ "$try" -ge 10 ]; then
      echo missing
      return
    fi
    sleep "$pause"
  done
  echo timeout
}

for attempt in 1 2 3; do
  head=$(gh api "repos/$GITHUB_REPOSITORY/pulls/$number" --jq .head.sha)
  result=$(wait_for_ci "$head")
  case $result in
    success) ;;
    action_required)
      text="The new pictures are ready in $url. GitHub holds its checks until the owner chooses \"Approve workflows to run\" there; then squash-merge it. With the secret SCREENSHOTS_TOKEN this happens by itself (docs/development.md, Screenshots)."
      echo "::warning title=Screenshots wait for the owner::$text"
      echo "$text" >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
      exit 0
      ;;
    *)
      echo "::error title=Screenshots not merged::CI of $url ended with: $result."
      exit 1
      ;;
  esac
  if gh pr merge "$number" --repo "$GITHUB_REPOSITORY" --squash --match-head-commit "$head"; then
    echo "Merged #$number."
    exit 0
  fi
  echo "Attempt $attempt: not mergeable yet (main moved on?); updating the branch."
  gh api -X PUT "repos/$GITHUB_REPOSITORY/pulls/$number/update-branch" > /dev/null || true
  sleep "$pause"
done
echo "::error title=Screenshots not merged::$url could not be merged after three attempts; see its checks."
exit 1
