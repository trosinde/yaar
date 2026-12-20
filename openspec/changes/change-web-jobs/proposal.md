# Proposal: change-web-jobs

## Why
Architecture review 20.12.2026, smaller findings about YAAR Web:
- One queue for all projects: a project whose server does not answer held up every other until the time limit.
- Jobs were only in memory: a restart of the container lost what waited, without a word.
- Every opening of Train fetched from the rule repository inside the page request; a repository that did not answer held the page.

## What Changes
- **One queue per project**, up to three projects at once.
- **Waiting jobs survive a restart.** A job the server was killed in is shown as failed and not started again by itself. A normal stop lets it
  wait for the next start.
- **Train shows what the server has** and when it looked; asking the repository is a job, at most every five minutes. The first clone is
  one too.

## Impact
- Code: `ReviewJobs`, table `StoredJobs` (added to older databases at the start), `ProjectWorkspace.FetchRules`, pages Train, Rule gym, Jobs.
