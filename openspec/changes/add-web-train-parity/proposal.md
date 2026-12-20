# Proposal: add-web-train-parity

**Status: planned.** Nothing is built yet; the owner implements it on his computer. Wave 2, change 4 of 4; needs
`add-web-cost-estimate` (confirmation) and `add-web-reporting` (rule effectiveness page), both merged.

## Why
Train in YAAR Web covers measure, results, release and push (decision 83), but several steps of the manager are missing, so a
project admin who works only in the browser gets stuck: rules without a measurement are measured one by one, examples and
wiki pages need the manager or the command line, a problem the rule missed cannot be reported, and the web never says which
observe rule is ready for released – it does not use `ReportingService` for that at all.

## What Changes
- **"Measure untested"** on Train for admins: all rules whose next step is "measure" or that were measured with an older
  prompt (decision 80), with the estimate and "Start" from `add-web-cost-estimate`; one job per rule.
- **"Write examples"** and **"Write wiki pages"** on Train for admins: write `## Examples` into the rules and the wiki pages
  into the local rule folder (decisions 44, 45); they reach the rule repository only with "Commit and push" (decision 98).
  Rules without both synthetic cases are listed with the reason.
- **"Report a missed problem"** on the findings of a review, for everybody who decides on findings: rule, file and optional
  line; becomes a bad case of the pull request in the local rule folder, like in the manager.
- **"Ready for released"** from `ReportingService`: a mark on Train, the gym page and To do (block Train), and on rule
  effectiveness the buttons "Release as released" and "Back to gym" for admins; "Back to gym" opens the gym page with the
  measurement confirmation.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: training in the browser gets "Measure untested", examples and wiki pages, missed problems and the readiness for
  released.

## Impact
- `src/Yaar.Application`: `ProjectWorkspace` exposes `TrainService.Untested`, `RuleDocsService.WriteExamples` / `WriteWiki`,
  `ReviewService.Missed` and the readiness rows of `ReportingService` for one project.
- `src/Yaar.Web`: `Train.razor`, `RuleGym.razor`, `Findings.razor`, `Todo.razor`, `Reporting/Effectiveness.razor`.
- Screens: manager boards "Train · Gym" (Measure untested), NO-PRDetail (Report a missed problem), "Rule effectiveness" (From
  observe to released) of the design canvas "YAAR Fat Client – UI-Design" in the web frame; Night Ops guideline
  `docs/design/ui-guideline.md` (decision 65).
- Tests: `Yaar.Application.Tests`, `Yaar.Web.Tests`, end-to-end tests `GymTests`, `ReviewTests`.
- Docs: manual chapter 16 (Train and findings in the browser, remove what now works from the "stays in the manager" lines).
