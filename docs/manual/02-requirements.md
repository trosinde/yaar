# Requirements

| What | Needed | Check |
|---|---|---|
| Windows | Windows 10 or 11, 64 bit | – |
| git | 2.44 or newer on the PATH | `git --version` |
| Azure DevOps | Azure DevOps Server (on-prem) or Services; read access to the code repository, "Contribute to pull requests" to post comments | open the repository in the browser |
| Rule repository | A git repository with `rules/<category>/<name>.md`, or a local folder | – |
| Model source | An API key for an endpoint in the OpenAI format, **or** a GitHub Copilot license, or both | see [Models and costs](09-models.md) |
| AI assistant | OpenCode Desktop (install it yourself from <https://opencode.ai/download>; the YADE setup does not include it) or GitHub Copilot CLI – needed only to improve rules | `opencode --version` or `copilot --version` |

## Sign-in to Azure DevOps

YADE uses your Windows sign-in to Azure DevOps Server. If that does not work (for example Azure DevOps Services, or a
server outside your domain), create a personal access token with the scope **Code (Read)** – plus **Code (Read &
write)** if you want to post comments – and put it into the environment variable `YADE_AZDO_TOKEN`.

Git itself signs in through its credential helper (Git Credential Manager), as for every other repository.

## Sign-in for the models

- **API key endpoint**: you get the key from whoever runs the endpoint. `yade setup` stores it encrypted for your
  Windows user.
- **GitHub Copilot**: `yade setup` signs you in once with a code in the browser (or later `yade models copilot login`).
  A sign-in of the GitHub Copilot CLI works too.
  Alternatively a GitHub token in `YADE_COPILOT_TOKEN`.
