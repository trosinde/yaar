# Design: add-web-review

## D1 Workspace per project

`ProjectWorkspace(WorkspaceSettings)` in `Yaar.Application` builds a `YaarEnvironment` whose variables hold only this
project's values: `YAAR_AZDO_TOKEN`, `YAAR_API_KEY`, `YAAR_MODELS`, `YAAR_CACHE`, `YAAR_REVIEWS`, `YAAR_STATS`, all
inside `/data/projects/<name>`. Git gets `http.extraHeader: Authorization: Basic …` through `GIT_CONFIG_COUNT/KEY/VALUE`
for its own processes only. No process-wide variable is set, so reviews of different projects never mix secrets.

## D2 Review

`Review(repository, pullRequest)`: update the rule folder, write `models.json` with the project's endpoint, plan with the
active rules (observe and released, as `yaar review` without filter), run, save. The saved review is the same file the
command line writes.

## D3 Jobs

`ReviewJobs` is a hosted service with a channel; one review at a time. A pull request that waits or runs is not queued
twice. Jobs live in memory (last 100); each end writes an audit entry. The page "Jobs" reloads every 3 s while one runs.

## D4 Who starts a review

Only `Permissions.CanStartReview` (server admin, project admin of the project). The page hides the button and the
checkboxes for everybody else; the form handler checks again and answers 403. The scheduler starts reviews as
"schedule".

## D5 Scheduled reviews

`ReviewScheduler` looks every minute at projects with `AutoReview`; after `PollMinutes` it lists the open pull requests
and queues those without a saved review of their current source commit.

## D6 Decisions

`FindingDecisions` keeps one decision per finding of a saved review (project, repository, pull request, source commit,
number): posted, wrong (with a reason, required, decision 73) or skipped. "Post" posts through `ReviewService.Apply`;
"Wrong" writes the pull request case into the local rule folder (`ReviewService.FalsePositive`); pushing it comes with
`add-web-gym`. A new commit starts with no decisions.

## D7 Schema upgrade

`SchemaUpgrade` adds missing tables and columns with fixed SQL after `EnsureCreated`; nothing is dropped.

## D8 End-to-end

`tests/Yaar.Web.EndToEnd/fake/fake.py` answers the Azure DevOps calls (pull request 42, threads, posting) and the model
calls (finds the swallowed exception) like `ReviewFixture`; `make-repos.sh` makes the bare code and rule repositories,
mounted at `/e2e`. Stage "review": admin creates a project on the fakes, starts a review, posts a finding; a reviewer sees
the result without "Review selected" and decides a finding.
