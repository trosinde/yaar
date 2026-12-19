# Pull request check in the pipeline

`yade review pipeline` is the pull request check for the build pipeline (roadmap 10, decision 57): it runs only the
**released** rules, posts each finding as a comment (once – a later run does not comment the same finding at the same
line again) and ends with exit code **2** when a finding is `major` or `critical`, so the build validation fails and the
pull request cannot be completed. Severities in the comments: 🔴 critical, 🟠 major, 🟡 minor.

| Exit code | Meaning |
|---|---|
| 0 | passed: no finding at `--fail-on` or above |
| 2 | gate failed: at least one finding at `--fail-on` or above ("action required") |
| 1 | error, or no released rule could be checked (for example a wrong model key) – fails the build too |

## How the pieces fit

1. A **build pipeline** in the code repository runs `yade review pipeline` on the pull request.
2. A **branch policy "Build validation"** on the target branch (for example `main`) starts that pipeline for every
   pull request into the branch and blocks the merge while it fails.
3. The pipeline's **build service identity** reads the pull request and posts the comments; it needs the permission
   "Contribute to pull requests" on the repository.

## 1. Pipeline

Azure Repos does not start YAML pipelines through a `pr:` trigger; pull request validation runs through the branch
policy (step 2). Keep the pipeline from running on every push with `trigger: none`. The step template
`templates/azure-pipelines/yade-pr-check.yml` of the YADE repository holds the YADE step; copy it into the code
repository (or a shared template repository) and use it like this:

```yaml
# azure-pipelines/yade-review.yml in the code repository
trigger: none            # started by the branch policy "Build validation" only

pool:
  name: Default          # a Windows agent; yade.exe is a Windows program

resources:
  repositories:
  - repository: rules    # the rule repository of the project
    type: git
    name: <project>/<rule repository>
    ref: main

steps:
- checkout: self
- checkout: rules        # into $(Build.SourcesDirectory)\<rule repository>
- template: templates/yade-pr-check.yml
  parameters:
    rules: $(Build.SourcesDirectory)\<rule repository>
    failOn: major        # critical, major, minor or none
```

The template runs, in PowerShell:

```powershell
& "$(Agent.ToolsDirectory)\yade\yade.exe" review pipeline <rules folder> --fail-on major
exit $LASTEXITCODE
```

with `SYSTEM_ACCESSTOKEN: $(System.AccessToken)` and `YADE_API_KEY: $(YADE_API_KEY)` in `env`. In the build, YADE
takes the repository and the pull request from `BUILD_REPOSITORY_URI` and `SYSTEM_PULLREQUEST_PULLREQUESTID`, and signs
in with `SYSTEM_ACCESSTOKEN` as bearer token (a `YADE_AZDO_TOKEN` would win). Each finding also appears as an error
(at the gate) or warning (below) in the build summary, with file and line.

Options of `yade review pipeline <rules folder>`:

| Option | Default | |
|---|---|---|
| `--fail-on critical\|major\|minor\|none` | `major` | severity that fails the build; `none` only reports |
| `--category <name>` | all | only rules of one category |
| `--no-comments` | comments on | report only, post nothing |
| `--repo <url>`, `--pr <id>` | from the build | for a run outside a build |
| `--models-file`, `--cache`, `--parallel`, `--reviews`, `--stats` | as `review run` | |

What YADE needs on the agent:

| Item | Where it comes from |
|---|---|
| `yade.exe` | the release zip `yade-<version>-win-x64.zip` (see [Installation](13-command-line.md#install-with-the-zip)) |
| Rule repository | checked out as a second repository (above); on Azure DevOps Server it must be in the same collection |
| Model endpoint and key | `models.json` (endpoint) and the key as a **secret** pipeline variable `YADE_API_KEY`; the pipeline uses the endpoint, not GitHub Copilot ([Models and costs](11-models.md)) |
| Access to Azure DevOps | the build identity's token `System.AccessToken`, passed to the step in `env` |

## 2. Branch policy "Build validation"

In the code repository: **Project settings › Repositories › <repository> › Policies**, then the branch (for example
`main`) › **Build validation** › **+**:

- Build pipeline: the pipeline of step 1
- Trigger: **Automatic** (every push to the pull request)
- Policy requirement: **Required** (the merge waits for a green run)
- Build expiration: for example "Immediately when main is updated", so a new run checks against the newest target

From then on every pull request into `main` runs the pipeline; when the YADE step fails on `critical` or `major`
findings, the pull request cannot be completed until they are fixed (or the policy is bypassed by someone allowed to).

## 3. Permissions of the build identity

The pipeline runs as **<project> Build Service (<collection>)** (or the collection-wide build service, depending on
the job authorization scope). In **Project settings › Repositories › <repository> › Security** give that identity:

- **Read** – to read the pull request and its changes
- **Contribute to pull requests** – to post the findings as comments

For a rule repository in another project, the build identity also needs **Read** there (or turn off "Limit job
authorization scope" for that pipeline type).

## Read more in the Azure DevOps documentation

On Azure DevOps Server switch the version selector at the top of each page (for example "Azure DevOps Server 2022").

- [Branch policies and settings](https://learn.microsoft.com/en-us/azure/devops/repos/git/branch-policies?view=azure-devops) – build validation, required policies, bypass
- [Build Azure Repos Git repositories](https://learn.microsoft.com/azure/devops/pipelines/repos/azure-repos-git) – pull request validation through branch policies, draft pull requests
- [`pr` trigger in YAML](https://learn.microsoft.com/en-us/azure/devops/pipelines/yaml-schema/pr) – why `pr:` does not apply to Azure Repos Git
- [Troubleshoot pipeline triggers](https://learn.microsoft.com/en-us/azure/devops/pipelines/troubleshooting/troubleshoot-triggers) – when the validation build does not start
- [Access repositories, artifacts and other resources](https://learn.microsoft.com/azure/devops/pipelines/process/access-tokens) – build service identities and their permissions
- [Run Git commands in a script](https://learn.microsoft.com/en-us/azure/devops/pipelines/scripts/git-commands?view=azure-devops&tabs=yaml#allow-scripts-to-access-the-system-token) – make `System.AccessToken` available to scripts
- [Default permissions and access](https://learn.microsoft.com/en-us/azure/devops/organizations/security/permissions-access) – what "Contribute to pull requests" allows
- [Logging commands](https://learn.microsoft.com/azure/devops/pipelines/scripts/logging-commands) – how the findings appear as errors and warnings in the build
- [Templates](https://learn.microsoft.com/en-us/azure/devops/pipelines/process/templates) – using the step template
- [Check out multiple repositories](https://learn.microsoft.com/en-us/azure/devops/pipelines/repos/multi-repo-checkout) – the rule repository next to the code
