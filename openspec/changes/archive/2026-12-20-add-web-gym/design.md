# Design: add-web-gym

## D1 Rule folder

The clone in `/data/projects/<name>/rules` is created on first use and then left alone: "Update rules" pulls, releases
and the cases of "Wrong" are local commits or changes until "Commit and push". The page shows commits to push, commits
behind and changed files. This keeps the decision of decision 67 – nothing bypasses the repository's policies: a push
that a branch policy refuses shows git's message.

## D2 Measure

`ProjectWorkspace.Measure` prepares with `GymService.Prepare` (gym models and runs of `yaar.json`), runs and saves the
result with `GymService.SaveResult`, like `yaar gym measure`. The measurement is a job of the queue; the job shows
"run n of m".

## D3 Release

`GymService.Release(…, commit: true)` with the proposed model; examples are required for released (decision 44). The
commit author is "YAAR Web"; the person is in the audit log.

## D4 Rights

`Permissions.CanSeeTrain` for the area, `CanEditProject` for Measure, Release, Update and Push; the form handlers check
again.
