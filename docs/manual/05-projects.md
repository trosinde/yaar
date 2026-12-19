# Projects

A project ties together what YADE needs for one product:

- the **code repository** in Azure DevOps and the **target branch** – only pull requests into this branch are reviewed,
- the **rule repository** and its **branch** – the rules of that branch apply,
- the **models** the gym compares and the **default model** for rules without their own model (both stored in the rule
  repository, so the whole team uses the same).

Projects are stored for your Windows user only. Choose the project you work on under **Project** at the top left of
the window.

## Add a project

Settings › **Projects** lists your projects. **Add project** opens the form (the setup assistant shows the same form
as its last step):

![Settings › Projects with the project demo, its code repository, target branch and rule folder, and the buttons Add project, Edit, Sync rules and Remove](images/settings-projects.png)

| Field | What to enter |
|---|---|
| Name | a short name, for example `demo`; it appears in the project list and in the tray menu |
| Code repository (Azure DevOps Git URL) | copy it from the browser while you look at the files of the repository; it contains `/_git/`, for example `https://devops.example.local/tfs/DefaultCollection/Demo/_git/app` |
| Target branch | usually `main`; only pull requests into this branch are reviewed |
| Rule repository (Git URL) | the git address of your team's rule repository; empty for a local folder |
| Rule branch | the branch whose rules apply, usually `main` |
| Rule folder | where the rules lie on your computer: YADE clones the rule repository there, or uses the local folder you give |

**Check** next to a field tries it at once: it reads the branches of the repository, the open pull requests into the
target branch and the rules of the folder, and says what is wrong (no access, unknown branch, a rule file with an
error). **Save** runs all checks again; **nothing is saved before the checks pass**.

## Change, sync, remove

| Button | What it does |
|---|---|
| **Edit** | the same form with the stored values |
| **Refresh** | the same as Refresh on the Rules page: fetches the newest rules of the rule branch (only fast-forward; it says why when it cannot, e.g. local changes) and checks every rule and test case |
| **Remove** | forgets the project; nothing in the repositories or the rule folder is deleted |

The page **Rules** has **Refresh**, which syncs the same way and also checks the rules, and shows when the server has
new commits of the rule branch. After **Save** the form closes and the project is selected; **Cancel** closes it
without saving.

## The rule branch

YADE never switches branches in your rule folder. If someone checked out another branch there, the manager shows
under the project: "rule folder is on 'feature/x', project expects 'main'" with **Copy command**; run the copied
`git checkout main` in a terminal in the rule folder.

## Gym models and default model

The **gym models** are the models the gym compares when it measures a rule; the **default model** is used by rules
without a model of their own. Both live in `yade.json` of the rule repository. Choose two or three models of
different price: the gym starts with the cheapest and tries the next only when needed.

Choose both on the page **Gym** or in Settings › **Models and prices** with **Choose models** ([chapter 7](07-gym.md#choose-the-models)), or in the rule
repository settings below. On the command line:
`yade models select --project demo`; the default model in `yade projects edit demo`.

## Rule repository settings

**Edit** shows below the project the section **Rule repository settings** with everything of `yade.json` – you never
have to open the file:

| Setting | What it does |
|---|---|
| Default model, gym models | **List models** shows your models cheapest first; tick the gym models |
| Minimum bad / good cases | how many synthetic cases a rule needs before it can be measured |
| Wiki folder, page address | where the wiki pages are written, and the address review comments link (filled by **Update wiki**; enter it when the wiki lives elsewhere) |
| Ready for released, noisy | pull requests and precision for the hint "ready for released", and the precision below which a rule counts as noisy |
| Usage statistics | record which rules applied, and after how many reviews the marks start |
| Levels, severities | ids, labels, definitions and examples (one per line) that the gym uses to propose level and severity |

**Save rule repository settings** checks the file like every command (nothing is saved when a value is wrong), keeps
everything the form does not show (for example thresholds per rule) and commits `yade.json`; push it on the page Rules.
