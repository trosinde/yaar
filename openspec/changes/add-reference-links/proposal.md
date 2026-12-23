# Change: add-reference-links

## Why

Many screens show the number of a pull request or the id of a rule as plain text. Whoever wants to see it has to remember the number and look
for it on another page (owner, 2026-12-22, with a photo of "Last run"). Some tables do have the link ("Open pull requests", "Rules", the gym,
"By rule" in the quality report), so the same id is a link on one page and dead text on the next.

## What Changes

- Every pull request number and every rule id in the manager and in YAAR Web is a link, on every page, with the same target:
  - rule id → the rule in Train,
  - pull request number → its findings in YAAR; without a review → the pull request in the browser, marked with ↗.
- Two controls, `RuleLink` and `PullRequestLink`, in the manager and in YAAR Web. No page builds such a link itself.
- A fixed check in the pipeline: a pull request that shows an id without a link fails the build. It reads the source of every screen and the
  rendered pages.

## Impact

- Specs: ui-design, web-client.
- Code: `Themes/Styles.xaml`, `GridTable`, the views of the table in design.md, components of `Yaar.Web`, `DesignGuidelineTests`,
  `WebDesignTests`, `tools/Screenshots`, `ci.yml`, end-to-end tests.
- After `add-back-navigation` (16s): a link into another area needs the way back.
- Decision 134, roadmap 16t.
