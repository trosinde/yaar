# Design: fix-incomplete-pull-requests

## D1 Required and optional fields
Required: `pullRequestId`, `sourceRefName`, `targetRefName`. Optional: title, author, creation date, both merge
commits (empty string when missing), `repository.remoteUrl` (fallback: `<collection>/<project>/_git/<repository>`
of the configured URL). Missing required field: "Azure DevOps answered pull request 17 without targetRefName"
(or "a pull request without pullRequestId").

## D2 Access check
`BranchesAsync` decides whether the URL is accepted. The pull request count is a second, separate call; on failure the
dialogue prints `ok (sign-in), default branch main; open pull requests not readable: <reason>` and goes on.

## D3 Review without merge commits
`Reviewer` checks both commits before touching the cache: "pull request 17 has no merge commits from Azure DevOps yet
(merge not computed or in conflict); open it in the web UI and try again".
