# Proposal: add-github-host

**Status: planned.** Nothing is built yet; the owner implements it on his computer, where a test repository and a token are at hand.

## Why
YAAR reads pull requests only from Azure DevOps. The repository of YAAR itself is on GitHub, so its own review rules (architecture,
security, access, jobs) can be measured in the gym but never run on its pull requests. Owner, 20.12.2026, after the
architecture review.

## What Changes
- **Pull requests of github.com** can be reviewed, decided on and commented like those of Azure DevOps, in the manager, the command line
  and YAAR Web.
- **The address decides**: YAAR sees from the repository URL whether it is GitHub or Azure DevOps. Nobody chooses a type.
- **Setup asks for what GitHub needs**: guided project setup, the project form of the manager and the project settings of YAAR Web ask for a
  GitHub token when the address is on GitHub, say which rights it needs, and test it.
- The rule repository may be on either side, independent of the code.

## Not in this change
- `add-github-publish`: gym results, releases and wiki pages through pull requests on GitHub.
- `add-github-webhook`: webhook of YAAR Web and a template for GitHub Actions.
- GitHub Enterprise Server.

## Impact
- Code: `Yaar.Core/Review` (interface, GitHub client), `YaarEnvironment`, `ReviewService`, `ProjectService`, `ConnectionCheckService`,
  `ProjectWorkspace.GitAccess`, project dialogue, project form, project settings in YAAR Web, settings transfer.
- Azure DevOps behaves as before.
