# Review pull requests

A review runs the rules in review – status observe and released – on open pull requests into the target branch, and
saves the findings on your computer. **Nothing is posted** until you decide, finding by finding.

## To do

**To do** is the start page. It shows what waits for you:

![The page To do: 3 findings in pull requests #43 and #42 waiting for a decision, Run review now with the last filters, DEMO-001 waiting in training](images/todo.png)

- **Go through n findings** at the top right (or Enter) opens all findings one by one, most severe first.
- **Review** – the pull requests with findings that wait for a decision; **Go through** next to a pull request opens
  only its findings. **Run review now** › **Start** starts a review with the category and status of your last run;
  **change** opens the page Run review first. **Open Review** goes to the open pull requests.
- **Train** – rules waiting for you, with their next step (for example **Release** for a rule that passed the gym).
  Observe rules that are **ready for released** stand on top; the others say what is missing.
  **Open Train** goes to all rules.
- Two numbers from the saved reviews on this computer, without asking Azure DevOps: **Critical or major · last 8
  weeks** – the share of reviewed pull requests with a critical or major finding of a released rule, against the 8 weeks
  before; **Open reporting →** opens the [quality report](10-reports.md#quality-report) – and **Reviews today** – what
  the reviews of today cost and how many model calls they made.

## Open pull requests

**Open pull requests** lists the open pull requests into the target branch with their last review:

![The page Open pull requests: pull requests 42 to 45 with title, author, last review, state, findings and decisions; filters All open, Needs decision, Changed since review, Not reviewed](images/pull-requests.png)

| Column | Meaning |
|---|---|
| Created | age of the pull request ("3 days ago"; the tooltip has the date) |
| Last review | when, with how many rules, which category and status |
| State | **up to date**, or **changed since review** – a new commit came in; its findings cannot be posted until it is reviewed again |
| Findings | ✓ clean, or the findings by severity |
| Decided | findings decided / all findings |

Tick pull requests in the first column (the box in its header ticks all shown ones) and press **Review 2 selected …**
to choose category and status for a review of only those. The number of a pull request opens
its findings; without a review it opens the pull request in the browser and shows **↗**. The findings of a changed pull request are those
of its older review: they cannot be posted, **Run again** at the top reviews it anew.

## Run review

**Run review** chooses what to check:

![The page Run review: category all categories, status observe + released, all 4 open pull requests into main, only rules without a result, at most 12 model calls; one line per pull request with its result](images/run-review.png)

1. **Category** – all, or the rules of one category (folder of the rule repository).
2. **Status** – observe + released, released only, or observe only.
3. **Pull requests** – all open into the target branch, or the ones you selected. **Only rules without a result for
   the current commit** (on by default) runs what is missing: new rules, changed rules and rules that failed last time. The
   other results stay, with your decisions, and cost nothing. After a new commit every rule runs again. Untick it to run all
   rules again.

Before you start, the page shows the most model calls it can take, without the second question for an
[incomplete finding](#the-comment); a rule without a changed file it applies to costs
nothing. **Start review** runs as a job: you can leave the page. Each pull request gets one line with its result –
clean, the number of findings, or the error, and "3 rules run, 38 kept" when only some rules were missing; the number of the pull request opens its findings. **Stop** ends the run;
reviews finished before stay saved. While the run goes on you can open other pages: a bar above them leads back.

A rule counts as changed when its text, the files it applies to or its model changed. Another severity, level or status is
taken over without a new run. A rule that is switched off, deleted or back in draft leaves the review with the next run.

**Usage statistics** go to the rule repository right after the run: one push to the branch `yaar-stats` per run, so
the costs in Reporting › Costs include it for the whole team. Without network or rights they stay on this computer and
the daily collection ([chapter 9](09-automation.md)) tries again; the run itself is never marked as failed for it.

## Last run

**Last run** shows the result of the saved reviews with one tab per rule category. Each tab is one table: pull requests
as rows, rules as columns, the worst finding first. Light, PR, title and author stay in place while you scroll through
the rule columns. **Click a cell** and the panel on the right lists its findings – a rule cell the findings of that rule
in that pull request, the title the findings of the whole pull request – with **Go through these findings**. The number of a pull request opens its
findings at once, the id in a column header opens the rule.

![The page Last run: review overview per category with the pull requests that have findings, the rules with a hit and the clean pull requests in one line](images/last-run.png)

✓ checked, nothing found · – no file of the pull request for this rule · the coloured marks are critical, major and
minor with the number of findings · × not run · ° rule in observe · **Hits**: pull requests with a finding / pull
requests checked. **Full matrix** shows every pull request and every rule in one wide table per category; **Only hits**
goes back. The command line also writes the overview as
a page for the browser (`yaar review overview --open`).

**Group findings** appears while reviews from before are not grouped yet ([below](#findings-with-one-cause)). It says what the
model calls cost and asks first; no rule runs again and your decisions stay.

## Diagrams in PNG files

A review also reads architecture diagrams, when the picture brings its diagram along. In draw.io choose **File › Export as ›
PNG** and tick **Include a copy of my diagram**; a file saved as `.drawio.png` has it always.

The rules then see what the diagram says, not how it looks: which shapes there are, which box they stand in, and what is
connected with what, for example:

```text
page [Context]
  box [Order Worker] in [Shop]
  connection [Order Worker] -> [Billing Database]: writes
```

- Only changes of the content count. Moving a box or another colour changes nothing for the review.
- The rule must apply to the picture: a rule without `applies_to` sees every file, one with `applies_to` needs a pattern such as
  `docs/**/*.png`.
- A finding in a diagram quotes the shape or connection. Its comment stands on the file in the pull request, not on a line.
- A PNG without the diagram, such as a screenshot or a photo, cannot be read; YAAR does not guess from the picture.

## Going through findings

**Go through findings** (on To do, Run review or Last run) lists all findings on the left – severity, rule, level, pull
request, file and line, and what you decided – most severe first over all pull requests. The chosen finding is shown on
the right; click another one in the list, or move with **‹ Previous** / **Next ›** (keys K and J, or ↑ and ↓):

![Going through findings: the list of three findings, the chosen one critical DEMO-003 Dispose disposable fields in src/Shop/InvoiceExport.cs line 5 with the code around the line and message and fix as they will be posted, and the comment field for Post, Wrong or Skip](images/finding.png)

You see the rule, file and line, why the code at this place breaks the rule and the concrete change – as they will look in
the pull request –, then the code around the line with syntax colours and the line marked. Below it is one field,
**Comment on your decision – Post, Wrong or Skip**, and the three buttons. Decide with a button or a key; the list shows
the decision and the next open finding comes up.

What belongs to the whole pull request stands in the bar below its title, not at the finding; the bar follows the pull
request of the chosen finding:

- **Rules in this review** counts what the rules of the review did – "1 with findings · 1 nothing found · 1 no matching
  file" –, so a rule that stayed silent is not mistaken for one that never ran. **Show** lists the rules in a panel at the
  side, in the groups with findings, failed, nothing found and no matching file. **reading limit reached** behind a rule:
  the model may read files in 8 rounds, then it has to answer with what it has read. Its findings are valid, but "nothing
  found" may be incomplete.
- **Report a missed problem …** opens a panel at the side ([below](#a-missed-problem)).

| Key | Button | What happens |
|---|---|---|

| P | **Post as comment** | the comment is posted on that line of the pull request under your Azure DevOps account; refused if the pull request changed since the review |
| F | **Wrong (false positive)** | stores the finding with your comment as a good test case of its rule ([below](#why-a-finding-is-wrong)); needs the comment; the manager offers to measure the rule again |
| S | **Skip** | nothing is posted |
| K / J | **‹ Previous** / **Next ›** | to the previous or next finding |
| O | **Open PR #… in Azure DevOps** | the pull request opens in the browser, at the file of the finding |
| W | **Rule … in the wiki** | the wiki page of the rule opens in the browser; without a wiki the finding says why and the rule opens in the manager |

The comment is optional for Post and Skip and is kept with the decision; it is never posted in the pull request – except
when you withdraw a posted comment ([Changing a decision](#changing-a-decision)). It is Markdown: links, lists, bold and code
([Writing the comment](#writing-the-comment)). Letters you type in the field are text, not keys: **Esc** gives the keys back
to the page and keeps the text, **Ctrl+Enter** in the field stores the finding as wrong. Text you typed for one finding
stays with it while you look at another one, until you leave the page.

Decisions are stored with the saved review; after a new commit and a new review the findings are undecided again.
**Run again** reviews the pull request again.

### Findings with one cause

One name used in five places, or one dependency that two rules report, is one problem and one correction. After a review YAAR
puts such findings together: one entry in the list ("OrderWorker.cs:11 · 5 places"), one decision, one comment.

- The finding shows the **cause** and every other place with its rule and message. The most severe one leads, production code
  before tests.
- **Post** writes one comment at the leading place. It names the others: "Also at: …", at most ten and then a number, and
  "Also violates: …" with the other rules.
- **Skip** counts for all places. **Wrong** counts for the leading rule only, with one test case: what another rule found there
  comes back as an entry of its own at the end of the list, because that rule may be right.
- One place is different? **Decide alone** takes it out of the group and shows its code.

First the same import line in several files is put together. For the rest a model is asked once per pull request, with the
findings only, not with the code of the pull request; when in doubt it leaves them apart. Findings of rules in **observe** are never
grouped with those of released rules. Every single finding stays stored: Last run and the reports count what each rule
found, To do and the numbers in the navigation count what you decide. Switch it off or choose another model under
**Settings › Project › Rule repository settings**. A rule needs no sentence such as "one finding per cause".

### Writing the comment

Both comments – on a decision and on a missed problem – are written in a small editor:

- Markdown is coloured while you type. The buttons above the field work on the selected text: **Link** (Ctrl+K – in the
  field it makes a link, elsewhere it opens the search), **Bold** (Ctrl+B), **List** and **Code**. **Link** on a selected
  word writes `[word]()` and puts the cursor where the address goes.
- Paste an address over a selected word and it becomes a link: `[guideline](https://dev.example.local/wiki/logging)`.
- Enter in a list starts the next entry; Enter on an empty entry ends the list. Tab leaves the field.
- As soon as the text has formatting, a preview below the field shows how it will look; plain sentences show none.
- Links work only to `http://` and `https://` addresses; HTML is shown as text and pictures are not loaded but shown as
  a link. A link opens in the browser; its address is in the tooltip.

A stored comment is shown formatted at the finding and in the rule detail; the list, tooltips and the log show it on one
line.

## Working on the same pull requests as a team

When several people go through the findings, each sees what the others decided. Every decision – posted, wrong or
skipped, with the reason – goes to the branch `yaar-stats` of the rule repository, together with your name in Azure DevOps
and the time. No code and no finding text go there. Everyone who opens the findings of that pull request then sees them:

- The column **State** shows the decision, and the name when someone else made it: `wrong · Demo Reviewer`. The tooltip
  and the line under the file say when and why: "Marked wrong by Demo Reviewer on 2026-12-21 14:02: The caller logs the
  exception."
- **Go through** starts at the first open finding and moves over the decided ones; To do and the tray count only the open
  ones. The buttons are off for a decided finding until you press **Change decision** (C).
- A YAAR comment that is already on the pull request at the place of a finding counts as posted, also when it came from
  the pipeline. **Post** never posts the same comment twice; it says "Already on pull request 42." instead.
- Two people who post the same finding at the same moment: one comment is posted, the other person reads "Already on pull
  request 42." When Azure DevOps does not answer about the comments, nothing is posted and the page says so.
- Two people who decide the same finding differently: the newer decision counts, the list shows `⚠ different decisions`.
- Each of you reviews the pull request on your own computer, so the model may put the same finding one or two lines
  apart. A decision still finds its finding when the line is at most 3 lines off (setting **Lines a shared decision may
  be off**, [Projects](05-projects.md)).

Your decision counts at once on your computer and is shared in the background. Without a connection to the rule
repository the page says "1 decision not shared yet: …"; it goes with the next reading of the pull requests or findings.
Decisions you made before this version are shared the same way, with your name. Teams that do not want names in the rule
repository untick **Share decisions with the team** in the project settings; then decisions stay on each computer.

The findings themselves stay on the computer that reviewed. In a team, set up [shared results](03-installation.md#sharing-reviews-in-a-team):
then Open pull requests shows per pull request whether its review is shared, and **Sync** and **Share now** send and fetch
reviews through YAAR Web. Without a server, export them under Settings › **Export and import** › **Review results**
([chapter 3](03-installation.md#take-the-review-results-along)).

### Changing a decision

Select a decided finding, press **Change decision** (C) and then P, F or S. Changing a decision of someone else asks
first ("Marked wrong by Demo Reviewer … Change to posted?") and needs a comment: the name of the field says so. What the
old decision did is taken back:

| Before | After | What YAAR does |
|---|---|---|
| posted | wrong or skip | answers the comment "Withdrawn: <your comment>" and closes its thread; the comment is not deleted |
| wrong | post or skip | deletes the test case that "wrong" added and publishes the deletion with the next review feedback |
| skipped | post or wrong | posts the comment or adds the test case, as for an open finding |

Withdrawing a posted comment is the one case in which your comment goes into the pull request: as the answer
"Withdrawn: …", readable by everyone there. The field says so in yellow before you type. Without a comment the answer is
"Withdrawn: the decision on this finding changed."

The old decision stays in the history on `yaar-stats`; the newest one counts, also for the precision in the reports.

## Why a finding is wrong

**Wrong** needs the comment field: say in a sentence or two why the finding is wrong, for example "The caller logs the
exception." With text, **Wrong** (F, or Ctrl+Enter in the field) stores it at once. With an empty field nothing is stored:
the cursor goes into the field and the page says "Say why the finding is wrong: the gym and the AI assistant use it to
improve the rule." A link in the comment – to the architecture documentation, a guideline, another pull request – is
welcome: see below.

YAAR writes a file into `evaluation/feedback/<rule>/` of the rule repository: the place in the pull request, what the rule said
and your comment – no code and not your name, but everyone with access to the repository can read it. Then it brings the file to the
rule branch by itself, through a pull request that completes on its own like gym results; the line below the buttons says when
it is there. Go on with the next finding meanwhile.

In the gym the place counts as a good case from then on: the rule must stay silent there. The comment keeps its lines,
so a list or code in it stays readable. **Improve in OpenCode** reads the comments to sharpen "Do not flag" and follows
their links – above all to architecture documentation: it compares the page with the rule, proposes what follows from it
with page and section, and offers the page as a source of the rule; when the page contradicts the rule or your comment,
it asks you. **Improve** inside YAAR does not open links; it names them. Measuring in the gym never sees the comment nor
its links: the rule has to work without help, as in a real review. You see the comments in the rule detail, tab
**Test cases**: the table on one line, the chosen case formatted below it.

Test cases with a comment of several lines are read by YAAR from this version on. Everyone in the team who measures the
rules should update: an older version may report such a file as an error.

## A missed problem

**Report a missed problem …** stands in the bar of the pull request, also when its review found nothing: click the number
of the pull request, wherever it stands. The button opens a panel: choose the **Rule** from the rules of the review, type or
paste the **File**, optionally the **Line**, and say **What did the rule miss?**. The comment is needed, for the same
reason as for Wrong. **Add bad case** adds a bad test case of this pull request – the rule should have found something
there – and goes the same way to the rule branch, without your name. Then **Measure … again now** shows whether the rule
finds it.

## The comment

A posted comment starts with a coloured mark – 🔴 critical, 🟠 major, 🟡 minor – then severity, level, rule id and title,
the line of code, why it breaks the rule at this place, the concrete change and a link to the rule's wiki page, where the
rule itself is explained (when the wiki is published,
[chapter 6](06-rules.md#examples-and-wiki)):

```text
🟠 **[major | L2] DEMO-001 No silent catch**

catch (InvalidOperationException)

The catch block swallows the InvalidOperationException of Process(), so a failing order is never noticed.

**Fix:** Log the InvalidOperationException with the order, or remove the catch block.

[Rule DEMO-001 in the wiki](https://…/?pagePath=/code/DEMO-001) · YAAR · rules at 0123456789ab
```

The line stands in a code block. YAAR checks without a model that it really stands in the file and that the text names
something of the code there; the line number follows the quoted line. If something is missing, the model is asked once more.
If it still quotes no real line, the finding stays and says **"The model quoted no line that stands in the file. Check the
place before you post."** – the comment then has no code block.

## Without a click

Reviews can run on a schedule, and findings of released rules can be posted for the authors you allow:
[Automation and posting](09-automation.md). In the build pipeline, `yaar review pipeline` runs the released rules on
every pull request: [Pull request check in the pipeline](14-pipeline.md).
