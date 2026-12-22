# Rules

## The page Rules

**Train** › **Rules** lists the rules of the current project, sorted by category, with one button for the next step.

![The page Rules: five demo rules with category, title, status, level, severity, test cases and the next step; Measure for DEMO-001 and Add cases in OpenCode for DEMO-002](images/rules.png)

Above the table: the branch and commit of the rule folder, new commits on the server, local commits not pushed, and
the number of errors in rule files. The buttons:

| Button | What it does |
|---|---|
| **Refresh** | fetch the rule repository, take new commits of the rule branch when no merge is needed (else it says why), check all rule files and test cases and read the rules again; errors are listed with file and line. Commits nothing |
| **Update wiki** | after one question: write the examples into the rules and one wiki page per rule, commit rule files, wiki folder and link template, push the rule branch; names every rule without examples and why ([below](#examples-and-wiki)) |
| **Update template** | after one question: bring the rule template in `templates/` to the current rule format and add a section per category to `templates/categories.md`; commit and push ([below](#template-and-categories)) |
| **Push** | only while local commits of the rule branch are not pushed: push them (fast-forward only, never forced) |
| **Measure untested (n)** | only when there is something to measure: measure all rules that have test cases and no measurement yet, after one question that names the rules and the most model calls; after an update of YAAR that changes its questions to the models the button says **Measure untested and outdated (n)** and takes the rules measured before along ([chapter 7](07-gym.md#measured-with-an-older-prompt)); otherwise the page says "All rules with test cases are measured." |

Every button explains itself in a tooltip. **View** above the table chooses **All**, **In review** (rules that run in a
review) or **Next step open**. **Category**, **Status** and **Level** are filtered in their column headers, as in
Excel: pick a value in the small list below the column title, **All** shows everything again. A click on a column title
sorts the table; the arrow shows the sorted column.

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
| **Add cases in OpenCode** | a bad or a good test case is missing | opens OpenCode in the rule folder; the prompt is on the clipboard – paste it |
| **Measure** | test cases complete, never measured | starts the measurement in the gym ([chapter 7](07-gym.md)) |
| **Improve in OpenCode** | measured, no model passed | opens OpenCode with the prompt to improve the rule |
| **Release** | draft with a passing model, or observe | opens the release panel |

An observe rule that did well in enough reviews says **ready for released** below its status; the tooltip shows the numbers. In the rule
detail the same line also says what a rule still needs, for example "checked on 4 pull requests (10 needed)". It is a hint, not a gate
([chapter 10](10-reports.md#rule-effectiveness)).

Status, model, level and severity change only through a release, never by editing the rule file by hand.

## The rule detail

A click on the id opens the rule: its title, category, level, severity, model and the files it applies to, the status
ladder (draft → observe → released → deprecated) and the buttons for this rule.

![The rule detail of DEMO-001 No silent catch after its release as observe, with the buttons Measure, Improve in OpenCode, Release as released and Demote to observe, the status ladder and the tabs Overview, Rule text, Test cases, Measurements, Examples and wiki, History](images/rule-detail.png)

| Button | What it does |
|---|---|
| Try on a pull request | a hint: in OpenCode the skill `yaar-improve` runs this rule alone on one pull request, you judge its findings and mistakes become test cases ([chapter 13](13-command-line.md#improve-a-rule-on-a-pull-request)) |
| **Measure** | measures the rule in the gym |
| **Improve in OpenCode** | opens OpenCode with the prompt to improve the rule text or its cases |
| **Release as observe** / **Release as released** | opens the release panel ([chapter 7](07-gym.md#release)) |
| **Demote to observe** | takes a released rule back to observe after one question; no measurement needed |

The tabs below show the rule's sections (Objective, Instructions, Pass when, Fail when, Do not flag), the rule text as
it is, the test cases, the measurements with the newest as a table, the examples and the wiki page, and the history of
the rule file. The tab **Examples and wiki** shows the wiki page as it is published, a link to it in Azure DevOps once
the wiki is published, and a note when the rule has no examples yet.

**OpenCode**: OpenCode Desktop is found by its `opencode://` link, its installed program (also when it was installed
without admin rights) or its folder under `%LOCALAPPDATA%\Programs`; if not, Settings › OpenCode says where the manager
looked; if it still finds nothing, enter the path of `opencode.exe` (or `OpenCode.exe`) there. With OpenCode Desktop the
manager opens a new session in the rule folder with the prompt filled in; OpenCode may ask first, and you send the prompt
yourself. With only the command-line OpenCode it starts `opencode` in a console in that folder. The prompt is always on the
clipboard as well – paste it when it is missing. How to change the way it opens: [chapter 3](03-installation.md#opencode-does-not-open).

## What a rule looks like

A rule is a Markdown file `rules/<category>/<name>.md` in the rule repository: a short header with id, title, status,
model, level, severity and the files it applies to, then the sections Objective, Instructions, Pass when, Fail when,
Do not flag and, when needed, Context. You write and change the text like any other file – best together with OpenCode and the YAAR skills. The
full format: [rules.md](../rules.md).

## What makes a good rule

- **A rule is for judgement.** What can be counted or looked up exactly belongs to an analyzer, dependencies between projects to
  an architecture test, known vulnerabilities to a scanner: they find every case and cost nothing per pull request. "More than five
  interfaces" is an analyzer's job; "these interfaces do not belong together" is a rule.
- **The model sees little.** It gets the changed files that match `applies_to`, with three lines around each change. It can read
  more files when it knows their path, but it cannot search or find callers. The names in a folder it sees only when the rule asks for it.
- **Need more? In this order:** widen `applies_to`; put a short fact into Context; name the file to read in
  Instructions; keep an overview file in the code repository and let the rule read it.
- **Documentation next to the code** works with a fixed file name: "For each changed file read `docs/README.md` in the same
  folder; if it is missing, try one folder up, at most three times." Every miss is another round, and after 8 rounds the
  rule ends with an error.
- **When the file names differ per folder**, let the rule list the folder: "Call `list_folder` on `docs` in the same folder and read the
  files whose names start with `design`; if there is no such folder, try one folder up, at most three times." It sees the names in this one
  folder, at most 200, not those in subfolders. Each listing is one of the 8 rounds. Only a rule that contains the word `list_folder`
  can do this, and everyone who runs it needs a YAAR version that knows it.
- **A rule that reads files or lists folders** needs a test case from a pull request: a synthetic case does not have those files.

The skills `yaar-new-rule`, `yaar-rule-discovery` and `yaar-gym-improve` ask these questions for you and say when another tool
fits better. A table of do's and don'ts and a checklist are in the
[README](https://github.com/trosinde/yaar#rules-dos-and-donts).

**Check rules you have:** ask your assistant "check the rules of demo" or "is DEMO-001 a good rule?". The skill `yaar-rule-check` reads
the rules, compares them with the list above and shows one line per rule, worst first: 🟢 well built, 🟡 could be better, 🔴 cannot
work like this or belongs to another tool – with the biggest point and the next step. A 🔴 rule that is on observe or released goes back to
**draft**; the skill names the reason and quotes the rule, and the reason stands in the commit message, so
your team sees later why. The commit is local until you push it. Any other change needs your yes. The
check measures nothing: whether a rule hits shows only the gym. The other skills run the same check at the end, after they wrote or
changed a rule.

## Template and categories

The folder `templates/` of the rule repository holds two files that YAAR never reads as rules:

- **`rule.md`** – the template for a new rule in the current format: every header field with a hint, the levels of
  `yaar.json`, every section. Write your team's own hints between `<!-- own -->` and `<!-- /own -->`; they stay on
  every update. A template you wrote by hand keeps its name and is kept as `<name>.previous.md` before it is replaced.
- **`categories.md`** – one section per category (folder below `rules/`) with **ID prefix**, **Belongs here**, **Does
  not belong here**, **Typical level** and **Examples**. Write the instructions in any language.

**Update template** writes both after one question, commits the folder and pushes the rule branch. For a new category
it adds an empty section with the id prefix of its rules; it never changes a section you wrote. Above the table the
page names every category without instructions.

When you ask OpenCode for a new rule, the skill `yaar-new-rule` first says whether a rule is the right tool, whether another
rule already covers it and what the model has to see. Then it reads both files, chooses the category whose "Belongs
here" fits, takes the next free id of its prefix and writes the rule in English as a draft; if no category fits, it
proposes a new one and waits for your yes. Command line: `yaar rules template --project demo [--write | --publish]`.
`yaar rules validate` warns when `templates/rule.md` is older than the rule format, so the skills never write from an
outdated template.

## New rules from review comments

**Train › New rules** finds rule candidates in what your reviewers already write in pull requests.

- **Whose comments** – on opening, the page reads the completed pull requests of the period (**3**, **6** or **12
  months**) and lists everyone who opened a review thread there, alphabetically and without numbers. Tick the people
  whose comments count; each tick is saved at once in `discovery.reviewers` of `yaar.json` (push it with the rule
  branch). People chosen earlier who wrote nothing in the period show "not found in this period". The filter field,
  **Select all** and **Clear** help with long lists. YAAR's own comments, bots, system threads, short remarks like
  "LGTM" and the author's threads in their own pull request never count.
- **Find candidates** – collects the comments of the chosen people on this computer (no model call, never into a
  repository, no names) and shows what reading them costs: "Read 42 review comments with gpt-4.1-mini? At most 3 model
  calls · about 0.05 USD". **Start** reads them with the default model of `yaar.json` through YAAR's own model access –
  no OpenCode needed (decision 118): one English problem sentence per comment, equal problems grouped into candidates,
  each checked against your rules. The button shows the estimate of the comments collected last time.
- **Candidates** – one table, most comments first: candidate, comments and pull requests, how many were fixed, level,
  category and **Covered by**. A candidate with at least 3 comments in 2 pull requests (`discovery.minComments` and
  `discovery.minPullRequests`) that no rule covers is ticked; the others are folded under **Single comments**. When an analyzer, an
  architecture test or a scanner finds the problem exactly, the line says "Better checked by …" and is not ticked; you
  can still tick it.
  - **Create N drafts and measure** writes one English draft rule per ticked candidate (`status: draft`, the next free
    id of the category, `sources` "review comments (rule discovery, <date>)") with one synthetic bad and one synthetic
    good case, then measures it in the gym, cheapest model first. Nothing is committed; push it with the rule branch.
  - **Add N as cases** adds a synthetic case to the rule that already covers the candidate; no new rule.
  - **Skip** notes the candidate in `evaluation/discovery.md` of the rule repository; later analyses leave it out.
  The table stays until the next analysis.
- **Find candidates in OpenCode** – collects the comments the same way and opens OpenCode with the skill
  `yaar-rule-discovery`, which asks YAAR for the analysis (`yaar rules discover analyze`) and talks the candidates through
  with you.

Results never show names or counts per person: the people only choose which comments are read.

## Examples and wiki

Every released rule shows one bad and one good example in its section "Examples"; YAAR copies them from the rule's
synthetic test cases. The section is documentation only: the model never sees it. A rule can only be released as
released when it has both examples.

**Update wiki** writes the examples into the rules and one page per rule into the folder `wiki/` of the rule
repository, plus an overview page with all rules, commits the rule files whose examples changed, the wiki folder and the
link template, pushes the rule branch and, the first time, asks Azure DevOps for the code wiki of that folder. From then
on every review comment links its rule's wiki page – also findings of reviews made before. A code wiki of the whole
rule repository works as well; the page path then starts with the wiki folder. The message names every rule without examples and why ("no good
case with code"). Never edit the pages by hand; change the rule and update again.

One step stays with you, once per rule repository: in Azure DevOps open Overview › Wiki › **Publish code as wiki**,
choose the rule repository, its branch and the folder `/wiki`
([Microsoft: publish a Git repository to a wiki](https://learn.microsoft.com/en-us/azure/devops/project/wiki/publish-repo-to-wiki)).
Until then "Update wiki" pushes the pages and says that this step is missing; update again afterwards.
