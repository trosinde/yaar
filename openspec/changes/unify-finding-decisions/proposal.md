# Proposal: unify-finding-decisions

## Why
Architecture review 20.12.2026 (owner request): the layers of decision 43 hold, with one exception. Deciding on a finding –
post, wrong, skip, change – is built several times, each with other behaviour:

| | Manager | YAAR Web | `yaar review apply` |
|---|---|---|---|
| Finding known by | commit, rule, file, line | running number | running number |
| Comment there already | posts nothing | posts again | posts again |
| Decision kept | file and branch | database | nowhere |

Causes found in the code:
- YAAR Web stores a decision under the **number** of the finding. A review of the same commit that runs again gives the numbers
  anew, so an old decision sticks to another finding: a new problem counts as decided, and "Change decision" can withdraw the
  wrong comment.
- YAAR Web posts first and stores afterwards, without looking at the pull request. Two reviewers who click at the same moment
  post two comments, and the second one gets an error page.
- When Azure DevOps does not say which comments are there, the manager took that as "none" and posted.
- A comment that belongs to a finding two lines away stopped the post of its neighbour.

## What Changes
- **One workflow** `FindingDecisions` in `Yaar.Application` for every client: looks at what counts now, posts or does not, takes
  back what the old decision did, keeps the new one. `ReviewWorkflow` (manager), `ReviewBoard` (YAAR Web) and `review apply`
  only call it.
- **Only the place differs**, behind `ITriageStore`: file next to the review plus branch `yaar-stats` (manager), the same file
  (command line), the database (YAAR Web).
- **A finding is its place**: commit, rule, file, line, and for two findings of one rule at the very same line which of them.
  The web page sends that back as a key, so a review that ran meanwhile cannot swap the finding.
- **One after the other**: decisions on a pull request wait for each other; the second person sees "Already on pull request 42."
  or "Finding 1 was decided meanwhile: posted by Ada."
- **No answer is not "no comment"**: without an answer of Azure DevOps about the comments nothing is posted or withdrawn.
- **`review apply`** does not post a comment again and keeps the decision for the manager on the same computer; `--reason` goes
  with it.
- **Existing decisions of YAAR Web** get the place of their finding from the saved review at the next start. One whose review is
  gone stays in the database as history and counts for nothing.
- An architecture test fails when a client matches, withdraws or stores decisions itself.

## Impact
- Code: `Yaar.Application` (`FindingDecisions`, `Triage`, `ReviewWorkflow`, `ReviewService`, `ProjectWorkspace`), `Yaar.Web`
  (`DbTriageStore`, `ReviewBoard`, `WebDb`, `SchemaUpgrade`, page Findings), `Yaar.Cli` (`review apply`).
- Data: four new columns and another unique index in the web database; `occurrence` as an optional field of shared decisions,
  which older versions ignore.
- Not part: sharing decisions between manager and YAAR Web (decision 85 stays), the pipeline's own check for comments, and
  `review false-positive`, which adds a test case while a rule is improved and never touches the pull request.
