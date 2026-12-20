# Requirements

| What | Needed | Check |
|---|---|---|
| Windows | Windows 10 or 11, 64 bit; no admin rights | – |
| git | 2.44 or newer | `git --version` in a terminal |
| Azure DevOps | Azure DevOps Server (on-prem) or Services; read access to the code repository, "Contribute to pull requests" to post comments | open the repository in the browser |
| Rule repository | A git repository of your team with the rules, or a local folder to try things | – |
| Model source | An API key for a model endpoint in the OpenAI format, **or** a GitHub Copilot license, or both. Optional: without one you read rules, results and reports | see [Models and costs](11-models.md) |
| OpenCode | OpenCode Desktop, only to write and improve rules with the AI assistant; install it yourself from <https://opencode.ai/download> | Settings › OpenCode in the manager |

Everything else – measuring, releasing, reviewing, reports – works without OpenCode.

## Sign-in to Azure DevOps

YAAR uses your Windows sign-in to Azure DevOps Server. If that does not work (for example Azure DevOps Services, or a
server outside your domain), create a personal access token with the scope **Code (Read)** – plus **Code (Read &
write)** if you want to post comments – and put it into the user environment variable `YAAR_AZDO_TOKEN`
(Windows Settings › System › About › Advanced system settings › Environment Variables). Start the manager again
afterwards.

Git itself signs in through its credential helper (Git Credential Manager), as for every other repository.

## Sign-in for the models

- **API key endpoint**: you get the key and the address from whoever runs the endpoint. The setup assistant stores the
  key encrypted for your Windows user.
- **GitHub Copilot**: the setup assistant signs you in once with a code in the browser. A sign-in of the GitHub
  Copilot CLI works too.
