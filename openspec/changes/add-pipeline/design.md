# Design: add-pipeline

## Decisions

### D1 One command for the pipeline
`review pipeline` instead of options on `review run`: the pipeline needs other defaults (released only, comments,
gate, variables of the build) and a different exit code; `review run` stays the local review that posts nothing.

### D2 No double comments
Every push to a pull request runs the check again. A finding is posted only when no thread of the pull request has the
same first line (`🟠 **[major | L2] DEMO-001 Title**`), file and line. A moved line gets a new comment.

### D3 Exit codes and issues
0 passed, 2 gate failed ("action required"), 1 error or no released rule checked (a broken model key must not pass the
gate silently). In a build (`TF_BUILD`), each finding is also a `##vso[task.logissue]` with file, line and rule id as
code, escaped as the agent expects (`%AZP25`, `%3B`, `%0D`, `%0A`, `%5D`).

### D4 Sign-in
`YADE_AZDO_TOKEN` first (a PAT, basic authentication), else `SYSTEM_ACCESSTOKEN` as bearer token, else the Windows
sign-in.
