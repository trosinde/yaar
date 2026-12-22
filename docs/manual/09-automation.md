# Automation and posting

Once you trust your rules, reviews can run without a click. Everything here is in Settings › **Automation and
posting** and Settings › **Notifications**, and is stored on your computer only.

![Settings › Automation and posting: scheduled run on weekdays at 07:10 and 13:10, rules observe + released, budget per run 0.50 USD, only rules without a result for the current commit, model calls at the same time 4, look for new pull requests every 15 minutes, collect usage statistics daily at 18:00; posting per author with Allow, Ask and Block](images/settings-automation.png)

## Scheduled run

| Setting | What it does |
|---|---|
| **Review all open pull requests on weekdays at** | times such as `07:10, 13:10`. The manager puts one task per time into the Windows task scheduler, for your user, without admin rights; it runs also when the manager is closed. A running manager takes the run over |
| **Rules** | observe + released, or released only |
| **Budget per run (USD)** | once it is used, no further pull request starts; the rest waits for the next run (one pull request can go over it). Empty means no limit |
| **Only rules without a result for the current commit** | saved results stay; only new commits and new, changed or failed rules cost model calls ([chapter 8](08-review.md#run-review)). A rule that failed three times at the same commit is left out until it or the pull request changes; a review you start yourself tries it again |
| **Model calls at the same time (1–16)** | how many rules of one pull request, or calls of a measurement, run at once; for reviews by hand, automatic runs and the gym. Pull requests run one after the other. Lower it when the endpoint limits requests |
| **Look for new pull requests every n minutes** | while the manager runs; the same run, so only what is missing costs |
| **Collect usage statistics into the rule repository daily at** | every review run already pushes its notes at its end; this daily collection only catches up what could not be pushed then, for example without network ([chapter 13](13-command-line.md#usage-statistics)) |

**Save** applies the settings. **Pause automation** (also in the tray menu) stops all of it; the tray icon turns grey.
Without [model access](11-models.md#without-model-access) no automatic review starts; the settings stay and the usage
statistics are collected as before.

**Run automation now** starts a run at once. Below the buttons: when the last automatic run was and what it found.

With [shared results](03-installation.md#sharing-reviews-in-a-team) the run first fetches the reviews of your colleagues –
a pull request they reviewed at its current commit counts as unchanged and costs nothing – and sends its own reviews at the
end.

## Posting per author

After an automatic run, what goes out under your name is decided per author of the pull request, with the name as
Azure DevOps shows it:

| Setting | Released findings | Observe findings |
|---|---|---|
| **Allow** | posted by themselves (refused when the pull request changed since the review) | wait for you in "Go through findings" |
| **Ask** (default, "Everyone else") | wait for you | wait for you |
| **Block** | recorded as skipped, never posted | wait for you |

Type a name and **Add author** to give one author a setting of its own. Which rules are released is shared in the rule
repository; this list is yours alone. Each automatic decision is stored like one of yours, with the reason
`automatic: Allow for <author>`.

## Notifications

Settings › **Notifications**:

- **After an automatic run with new critical or major findings** – a tray notification (on by default).
- **After an automatic run that left findings for you** – also when only minor findings wait (off by default).

A click on the notification opens the findings of that run.
