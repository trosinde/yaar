# Rules

## The page Rules

**Rules** (under Train) lists the rules of the current project, sorted by category, with one button for the next step.

![The page Rules: five demo rules with category, title, status, level, severity, test cases and the next step; Measure for DEMO-001 and Add cases for DEMO-002](images/rules.png)

Above the table: the branch and commit of the rule folder, new commits on the server, local commits not pushed, and
the number of errors in rule files. The buttons:

| Button | What it does |
|---|---|
| **Sync rules** | fetch the newest rules of the rule branch (only when the server has new commits) |
| **Check server** | look for new commits of the rule branch on the server |
| **Validate** | check all rule files; errors are listed with file and line |
| **Generate examples and wiki** | write the examples into the rules and one wiki page per rule ([below](#examples-and-wiki)) |
| **Publish wiki** | commit and push the wiki pages, and link every review comment to its rule's page |
| **Measure untested (n)** | measure all rules that have test cases and no measurement yet, after one question that names the rules and the most model calls |

The filters choose **All**, **In review** (rules that run in a review) or **Next step open**, and narrow by category,
status and level.

| Column | Meaning |
|---|---|
| # | number of the row |
| Rule | the id; a click opens the rule detail |
| Category | folder of the rule in the rule repository |
| Status | draft, observe, released, deprecated ([chapter 1](01-overview.md#the-life-of-a-rule)) |
| Level | L1 mechanical, L2 convention, L3 design, L4 systemic |
| Severity | critical, major, minor |
| Cases | test cases bad / good |
| Measured | date of the last measurement, ✓ and the model that passed, or ✗ |
| Next | the button for the next step |

| Next step | When | What happens |
|---|---|---|
| **Add cases** | a bad or a good test case is missing | opens OpenCode in the rule folder; the prompt is on the clipboard – paste it |
| **Measure** | test cases complete, never measured | starts the measurement in the gym ([chapter 7](07-gym.md)) |
| **Improve** | measured, no model passed | opens OpenCode with the prompt to improve the rule |
| **Release** | draft with a passing model, or observe | opens the release panel |

Status, model, level and severity change only through a release, never by editing the rule file by hand.

## The rule detail

A click on the id opens the rule: its title, category, level, severity, model and the files it applies to, the status
ladder (draft → observe → released → deprecated) and the buttons for this rule.

![The rule detail of DEMO-001 No silent catch with the buttons Measure, Improve in OpenCode, Release as observe and Demote to observe, the status ladder and the tabs Overview, Rule text, Test cases, Measurements, Examples and wiki, History](images/rule-detail.png)

| Button | What it does |
|---|---|
| Try on a pull request | a hint: in OpenCode the skill `yade-improve` runs this rule alone on one pull request, you judge its findings and mistakes become test cases ([chapter 13](13-command-line.md#improve-a-rule-on-a-pull-request)) |
| **Measure** | measures the rule in the gym |
| **Improve in OpenCode** | opens OpenCode with the prompt to improve the rule text or its cases |
| **Release as observe** / **Release as released** | opens the release panel ([chapter 7](07-gym.md#release)) |
| **Demote to observe** | takes a released rule back to observe after one question; no measurement needed |

The tabs below show the rule's sections (Objective, Instructions, Pass when, Fail when, Do not flag), the rule text as
it is, the test cases, the measurements with the newest as a table, the examples and the wiki page, and the history of
the rule file.

**OpenCode**: with OpenCode Desktop the manager opens the rule folder as a project; with only the command-line
OpenCode it starts `opencode` in a console in that folder. The prompt is always on the clipboard – paste it into
OpenCode. If the folder does not open, open the folder named in the message yourself.

## What a rule looks like

A rule is a Markdown file `rules/<category>/<name>.md` in the rule repository: a short header with id, title, status,
model, level, severity and the files it applies to, then the sections Objective, Instructions, Pass when, Fail when and
Do not flag. You write and change the text like any other file – best together with OpenCode and the YADE skills. The
full format: [rules.md](../rules.md).

## Examples and wiki

Every released rule shows one bad and one good example in its section "Examples"; YADE copies them from the rule's
synthetic test cases. The section is documentation only: the model never sees it. A rule can only be released as
released when it has both examples.

**Generate examples and wiki** writes the examples into the rules and one page per rule into the folder `wiki/` of
the rule repository, plus an overview page with all rules. Never edit the pages by hand; change the rule and generate
again.

**Publish wiki** also commits the wiki folder, pushes the rule branch and, the first time, asks Azure DevOps for the
code wiki of that folder. From then on every review comment links its rule's wiki page.

One step stays with you, once per rule repository: in Azure DevOps open Overview › Wiki › **Publish code as wiki**,
choose the rule repository, its branch and the folder `/wiki`
([Microsoft: publish a Git repository to a wiki](https://learn.microsoft.com/en-us/azure/devops/project/wiki/publish-repo-to-wiki)).
Until then "Publish wiki" pushes the pages and says that this step is missing; publish again afterwards.
