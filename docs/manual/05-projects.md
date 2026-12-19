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

![Settings › Projects with the project demo, its code repository, target branch and rule folder, and the buttons Add project, Edit, Refresh and Remove](images/settings-projects.png)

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
| **Refresh** | the same as **Refresh** on the Rules page: fetches the newest rules of the rule branch (only fast-forward; with local changes it says why it stopped), then checks every rule and test case. Commits and pushes nothing |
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
different price: the gym starts with the cheapest and tries the next only when needed. The setup assistant offers them right after the first project is saved, cheapest first with the price next to each
(**Save gym models** writes `yade.json`, not committed). On the command line:
`yade models select --project demo`; the default model in `yade projects edit demo`.
