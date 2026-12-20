# Manual images

The pictures in this folder and in [`docs/assets/`](../../assets/) are screenshots of the **real** YAAR Manager,
rendered by the dev tool [`tools/Screenshots`](../../../tools/Screenshots/) from the actual WPF views at twice the size
(1280 × 800, saved as 2560 × 1600). The tool runs the manager on a temporary folder with synthetic data only: the
project `demo` on a copy of the [demo rules](../../../demo/), a local code repository "app" with the pull requests 42
to 45 (open) and 31 to 37 (completed) by "Max Muster", "Erika Muster" and "Jonas Beispiel", an in-memory Azure DevOps
and in-memory models. No real servers, repositories, people or keys appear. Along the way it really measures
`DEMO-001`, releases it and runs a review, so the pages show real results.

| Picture | Page | Chapter |
|---|---|---|
| `setup.png` | setup assistant, step "Model source" | 3 |
| `search.png` | search (Ctrl+K) over "To do" | 4 |
| `tray.png` | tray menu | 4 |
| `settings-projects.png` | Settings › Project | 5 |
| `rules.png` | Rules | 6 |
| `rule-detail.png` | rule detail of DEMO-001 after the release | 6 |
| `gym.png` | Gym with the measurement of DEMO-001 | 7 |
| `release.png` | release panel of DEMO-001 | 7 |
| `todo.png` | To do | 1, 8 |
| `pull-requests.png` | Open pull requests | 8 |
| `run-review.png` | Run review after the run | 8 |
| `last-run.png` | Last run | 8 |
| `finding.png` | Going through findings | 8 |
| `settings-automation.png` | Settings › Automation and posting | 9 |
| `quality-report.png` | Quality report after "Review new PRs" | 10 |
| `effectiveness.png` | Rule effectiveness | 10 |
| `coverage.png` | Review coverage | 10 |
| `settings-models.png` | Settings › Model source | 11 |
| `settings-prices.png` | Settings › Models | 11 |

Pictures of YAAR Web (`web-*.png`), only the pages the manager does not have. They are taken in the browser
(Chromium, 1280 × 800 at twice the size) by the stage "screenshots" of the end-to-end tests
([`ScreenshotTests`](../../../tests/Yaar.Web.EndToEnd/ScreenshotTests.cs)) against YAAR Web on a fresh data folder:
the project `demo` with example addresses only (`devops.example.local`, `llm.example.local`), the accounts "Ada Admin",
"Paul Project", "Rita Reviewer" and "Rob Reviewer", and the self-signed certificate of `yaar.example.local`.

| Picture | Page | Chapter |
|---|---|---|
| `web-first-start.png` | Create the first server admin | 16 |
| `web-sign-in.png` | Sign in | 16 |
| `web-reviewer.png` | To do, signed in as reviewer | 16 |
| `web-project-settings.png` | Admin › Settings | 16 |
| `web-users.png` | Admin › Users | 16 |
| `web-user-new.png` | Add user with the one-time password | 16 |
| `web-members.png` | Admin › Members, as project admin | 16 |
| `web-change-password.png` | Change password at the first sign-in | 16 |
| `web-certificate.png` | Admin › Certificate | 16 |

README pictures in `docs/assets/`: `hero.png` (To do), `feature-gym.png`, `feature-review.png` (going through
findings), `feature-report.png` (quality report).

## Rendering the pictures again

No picture is made by hand: after every merge that changes the manager, `tools/Screenshots` or `demo`, the workflow
[Screenshots](../../../.github/workflows/screenshots.yml) renders the pictures again on a GitHub Windows runner and
brings changed ones to `main` through its own pull request from `bot/screenshots`, which it merges when the checks are
green; without the owner's token the owner approves them once. On pull requests it only renders them (artifact `screenshots`). Details: [development.md](../../development.md#screenshots).
Locally on Windows, from the repository root:

```powershell
dotnet run -c Release --project tools/Screenshots -- .
```

The file names stay the same so the links in the chapters and the README keep working.
