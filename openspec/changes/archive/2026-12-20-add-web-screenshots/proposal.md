# Proposal: add-web-screenshots

## Why

Chapter 16 of the manual describes YADE Web in text only. The owner asked on 20.12.2026 for screenshots of the parts
where YADE Web differs from the YADE Manager: signing in, accounts, roles and members, plus the server pages. As with the
manager, no picture is made by hand.

## What Changes

- **Stage "screenshots"** of `tests/Yade.Web.EndToEnd` (`ScreenshotTests`): on a fresh data folder it creates the first
  server admin, the project `demo` with example addresses, a project admin and a reviewer, and takes nine pictures in
  Chromium at 1280 × 800, twice the size: first start, sign-in, change password, reviewer's To do, project settings,
  users, add user, members, certificate.
- **Workflow "Screenshots"**: new job "Render web screenshots (Windows)" publishes `src/Yade.Web`, starts it on the
  Windows runner (Windows fonts, as in the users' browsers), runs the stage and uploads `screenshots-web`. The jobs that
  commit the pictures take both artifacts. Changes of `src/Yade.Web` and of the end-to-end tests start the workflow.
- **Small fixes the pictures showed**: the page heading no longer shows a focus frame after navigation (it still gets
  the focus for screen readers), the search box in the header is wide enough for its placeholder, and first start, To do
  and Reporting no longer speak of phases that are done.
- **Docs**: the pictures in manual chapter 16, listed in `docs/manual/images/README.md`; `docs/development.md` explains
  the job.

## Impact

- Capability `web-client` (delta). YADE Web: two lines of its style sheet and three hints.
