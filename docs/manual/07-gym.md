# The gym: measure and release

The gym answers one question: **does this rule find what it should – and only that – reliably, and with which model
is it cheapest?** Language models do not answer the same way every time, so the gym runs each example several times.

## Test cases

Each rule needs at least one **bad** case (the rule must find something) and one **good** case (the rule must stay
quiet). The column "Cases" on the page Rules shows how many a rule has; **Add cases in OpenCode** opens OpenCode, which writes
them with you. You also get cases on the way:

- a finding you mark **Wrong** in a review becomes a good case, with your comment ([chapter 8](08-review.md#why-a-finding-is-wrong)),
- **Report a missed problem …** of a reviewed pull request becomes a bad case, with what the rule missed
  ([chapter 8](08-review.md#a-missed-problem)).

The comments are for the people and the AI assistant that improve the rule; the gym itself never gives them to the model.

The cases live in the rule repository next to the rules (format: [gym.md](../gym.md)).

## Choose the models

The card at the top of the page **Gym** – the same one is in Settings › **Gym models** – shows the **gym models** with their number and the **default model**. **Choose
models** lists the models of your model sources, cheapest first:

- Tick the models the gym compares. The number of ticks is the number of models per rule; two or three of different price
  are enough. A saved model your sources do not offer stays in the list and says so.
- **Default model** is used by rules without a model of their own.

**Save models** writes both into `yaar.json` of the rule repository and commits it; **Push** on the page Rules shares it
with the team.

Settings › **Gym models** also has the **minimum cases**: how many synthetic bad and good cases a rule needs before the gym
measures it.

## Measure

**Measure** on the page Rules or in the rule detail starts the measurement; **Measure untested** measures all rules
with cases and no measurement yet. The page **Gym** shows it live; **Overview** goes back to the last measurement of
every rule from the rule repository (a click on the id opens the rule with all its measurements).

![The gym after measuring DEMO-001: model-a failed gate 1 with 3 of 5 runs on the bad case, model-b passed every run, gpt-4.1-mini was not measured because the cheaper model-b passed; below it the meaning of the boxes and the log](images/gym.png)

At the top the plan: cases × runs × models = the most model calls. **Cheapest model first**: the gym starts with the
cheapest of the gym models and the rule's own model, and tries the next one only when a model fails. A model that can
no longer pass is stopped early, with the reason.

Every finding must quote its line of code, say what is wrong at this place and name a concrete change. YAAR checks that
without a model. When something is missing, the model is asked **once** more; this second call comes on top of the plan and
counts in cost and time. It never adds or drops a finding, so it does not change what the gym counts.

How to read the boxes – one box per run, below them the result in words, for example "0 of 5":

| Box | Meaning |
|---|---|
| green, filled | the run did what it should: bad case found, good case clean |
| red outline | it ran, but did not do what it should |
| grey, dashed | it was skipped and never ran; below stands why: "skipped, gate 1 failed" (the model could no longer pass), or "cheaper model passed" |
| thin grey outline | it still waits for its turn |
| yellow with × | the run could not ask the model (network, time-out, error of the model source). YAAR tried three times; such runs count neither way, and the model is "incomplete" |

**Gate 1 passed**: every bad case found in at least 4 of 5 runs. A finding on a good case is a false positive; the
release refuses the model then (**gate 2**).

At the end the gym says what to do next:

| Ending | Button |
|---|---|
| Passed · model | **Release as observe** |
| No model passed gate 1 | **Improve** – YAAR proposes a change (see below); **Improve in OpenCode** – the same with the skill |
| Incomplete (× runs) | **Measure again** when the connection is back |

The list on the left shows the measurements of this window and those running or finished in the last day, also those
started on the command line. **Stop** ends a measurement; nothing is saved. Several measurements can run at the same
time; Settings › Automation and posting › "Model calls at the same time" sets how many calls run at once. The result is
saved in the rule repository, so your team sees it too.

**Published through a pull request.** When a measurement ends, YAAR puts its result on a new branch `yaar-gym/…` of
the rule repository, opens a pull request into the rule branch and sets it to complete by itself (squash, the branch
is deleted). Your rule folder stays as it is: unpushed commits and edits are not sent along. "Measure untested" sends
all its results in one pull request. When the branch policies allow it, the pull request completes within seconds and
the gym says `Result published to main (pull request …)`. When a policy holds it, for example a required reviewer, the
gym names it, the pull request waits with auto-complete on, and the gym page lists it under "Waiting to complete" until
it is done. YAAR never bypasses a policy; ask your Azure DevOps administrators for an exception for the branches
`yaar-gym/*` or the folder `evaluation/results/`. Without rights to create a branch the result stays local and goes
with the next measurement of the rule. **Sync rules** later takes the same file from the rule branch without stopping.

## Measured with an older prompt

Some updates of YAAR change what it asks the models – for example since findings must quote their line of code. An older
measurement then says little about today's reviews. You do not have to change or train the rules again, only measure them:
**Measure untested and outdated (n)** on the page Rules takes all of them after one question, and
`yaar rules list` says `measure again (older prompt)` behind their next step. Rules in observe and released keep running
until then. If a rule now fails a gate, improve it as usual.

## Release

**Release as observe** (in the gym, on the page Rules or in the rule detail) opens the release panel:

![The release panel of DEMO-001: release as observe with model-b, level L2 Convention, severity major, Propose level and severity, Publish to the rule branch through a pull request, Release and commit](images/release.png)

- **Level** and **Severity** – set them yourself, or **Propose level and severity** asks the model once.
- **Publish to the rule branch through a pull request** – the changed rule file and its newest result go to the rule
  branch through a pull request that completes by itself, as the gym results do; your rule folder is not committed.
  Without it YAAR makes a local commit that stays on your computer until you push.
- **Release and commit** checks both gates on the newest measurement, writes the status, the model, level and severity
  into the rule file and makes a commit in the rule repository.

The release refuses when:

| Message | Meaning | What to do |
|---|---|---|
| `gate 1 failed: …` | a bad case was found too rarely | improve the rule, measure again |
| `gate 2 failed: …` | the model reported a finding on a good case | improve "Do not flag", measure again |
| `measurement is older than …; measure again` | rule text or cases changed after the measurement | measure again |
| `measurement incomplete: …` | runs could not reach the model | measure again |
| `other changes are staged …` | your rule folder has staged changes | commit or unstage them first |

## From observe to released – and back

A rule in **observe** runs in every review, but you decide each of its comments. When it held up on real pull
requests, **Release as released** – no new measurement is needed. **To do**, **Rules**, **Gym** and the rule itself say
**ready for released** when it is, with the thresholds of your team; the report **Rule effectiveness** shows the details
([chapter 10](10-reports.md#rule-effectiveness)). Released needs a bad
and a good example with code in the rule ([chapter 6](06-rules.md#examples-and-wiki)).

If a released rule causes trouble, **Demote to observe** in the rule detail puts it back at once – no measurement, no
gates. Then improve it.

## Improve a rule that does not pass

**Improve** on the rule (also from the ending of the gym) does it without OpenCode, with the default model of `yaar.json`
– one model call, the button shows its cost. It reads the rule, its cases with the feedback from reviews, the last
measurement and the earlier attempts, and shows the proposal: the step that applies (the same three as below), which run
shows it, the change of the rule as a diff (Instructions, Fail when, Do not flag, Context or `applies_to`), and a
synthetic case. Nothing changes yet. A `<path: …>` in the diff is a file YAAR does not know: fill it in before you measure.

- **Accept and measure again** writes the change and the case, notes the round in
  `evaluation/results/<rule>/improvements.md` and measures again. Nothing is committed; push it with the rule branch.
- **Reject · go to step 3** keeps the text and asks only for a case. **Reject** drops the proposal.
- After three rounds without passing, YAAR stops asking and you decide: change the cases, go on in OpenCode or retire the
  rule.

**Improve in OpenCode** hands the rule, its cases and the last measurement to OpenCode with the skill
`yaar-gym-improve`. It checks in this order and stops at the first that applies:

1. **Overlap** – another rule finds the same problem: merge the two or retire one instead of tuning.
2. **What the model sees** – the model gets the changed files that match `applies_to`, with three lines around each change,
   and reads other files only when the rule names their path. If something is missing, better wording does not help: it proposes
   wider files, a fact in Context or a file to read. If only a search through all code would help, it says that an analyzer or an
   architecture test fits better.
   **Too specific or too general** – otherwise it names the run that shows it and proposes a change to the rule text; the file
   changes only after you agree.
3. **The case** – the rule is fine but a case is unclear or alone: it writes synthetic cases with you.

Then measure again. Each round is noted in the rule repository, so nothing is tried twice.
