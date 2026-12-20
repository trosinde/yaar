# Documentation

| Document | Content | For |
|---|---|---|
| [User manual](manual/index.md) | The YAAR Manager page by page with screenshots: installation, projects, rules, gym, review, automation, reports, models, troubleshooting; the command line and the skills; pipeline; reference. As PDF in every release | users and rule owners |
| [Architecture](architecture.md) | Layers, how a review and a measurement are made, models, the manager inside, files | developers and administrators |
| [Try it](try-it.md) | One guided pass through all commands with the demo rules | first-time users, the owner's acceptance checks |
| [Rule format](rules.md) | Header fields and sections of a rule file, `yaar.json` | rule authors |
| [Gym](gym.md) | Test case format, gates, cheapest model first, results, release | rule owners |
| [Review](review.md) | Projects file, Azure DevOps sign-in, review run, posting, false positives | users |
| [Model access](model-access.md) | Model settings, API key, GitHub Copilot, names across providers | users and administrators |
| [Repository cache](repo-cache.md) | How pull requests are fetched and cached | developers |
| [Development](development.md) | Build, tests, manual, screenshots, release, project layout, OpenSpec | developers and contributors |
| [Contributing](../CONTRIBUTING.md) | Branch, pull request, no project data | contributors |
| [Security](../SECURITY.md) | Report vulnerabilities confidentially | everyone |

More sources:

- [Decisions](decisions.md) – every decision made so far, numbered; never asked again.
- [Roadmap](plan/roadmap.md) – the order of the OpenSpec changes and their state.
- [Concept](konzept/yaar-konzept.md) – the original concept (German), the source of every change.
- [Spike: model endpoint](spikes/model-endpoint.md) – whether one endpoint serves models of all vendors.
- [OpenSpec](../openspec/) – specs (`specs/`) and changes (`changes/`) with requirements, decisions and tasks.
