# Pull request check in the pipeline

> **Status:** the YADE step for the pipeline is planned (roadmap 10, `add-pipeline`): released rules only, findings
> posted as comments, the run fails on `critical` and `major`. `yade review run` today never fails because of
> findings (exit code 1 only on errors), so it cannot block a merge yet. This chapter describes what you can prepare in
> Azure DevOps now; the YADE command is added here when roadmap 10 is done.

## How the pieces fit

1. A **build pipeline** in the code repository runs YADE on the pull request.
2. A **branch policy "Build validation"** on the target branch (for example `main`) starts that pipeline for every
   pull request into the branch and blocks the merge while it fails.
3. The pipeline's **build service identity** reads the pull request and posts the comments; it needs the permission
   "Contribute to pull requests" on the repository.

## 1. Pipeline

Azure Repos does not start YAML pipelines through a `pr:` trigger; pull request validation runs through the branch
policy (step 2). Keep the pipeline from running on every push with `trigger: none`.

```yaml
# azure-pipelines/yade-review.yml in the code repository
trigger: none            # started by the branch policy "Build validation" only

pool:
  name: Default          # a Windows agent; yade.exe is a Windows program

steps:
- checkout: self
  fetchDepth: 0
- powershell: |
    # yade.exe from the release zip, unpacked in a folder of the agent or a pipeline artifact
    & "$(Agent.ToolsDirectory)\yade\yade.exe" --version
    # YADE review step: comes with roadmap 10 (add-pipeline) – released rules only, comments on the pull request,
    # exit code 1 on critical or major findings, so the build validation fails.
  displayName: YADE review
  env:
    YADE_API_KEY: $(YADE_API_KEY)             # secret pipeline variable with the model endpoint key
    SYSTEM_ACCESSTOKEN: $(System.AccessToken) # the build identity's token, passed explicitly to the script
```

What YADE needs on the agent:

| Item | Where it comes from |
|---|---|
| `yade.exe` | the release zip `yade-<version>-win-x64.zip` (see [Installation](03-installation.md#with-the-zip)) |
| Rule repository | checked out as a second repository, or cloned by YADE from the project settings |
| Model endpoint and key | `models.json` (endpoint) and the key as a **secret** pipeline variable `YADE_API_KEY`; the pipeline uses the endpoint, not GitHub Copilot ([Models and costs](09-models.md)) |
| Access to Azure DevOps | the build identity's token `System.AccessToken`, made available to the script |

## 2. Branch policy "Build validation"

In the code repository: **Project settings › Repositories › <repository> › Policies**, then the branch (for example
`main`) › **Build validation** › **+**:

- Build pipeline: the pipeline of step 1
- Trigger: **Automatic** (every push to the pull request)
- Policy requirement: **Required** (the merge waits for a green run)
- Build expiration: for example "Immediately when main is updated", so a new run checks against the newest target

From then on every pull request into `main` runs the pipeline; once the YADE step fails on `critical` or `major`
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
