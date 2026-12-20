# Tasks: add-manager-reporting

## 1. Core and application
- [x] 1.1 Azure DevOps: completed pull requests with reviewers, comment threads; `release` in `yade.json`. Verify: `ReportingServiceTests` (fake answers), application build.
- [x] 1.2 `ReportingService`: quality plan, run and report; effectiveness with readiness and marks; coverage (D1–D4). Verify: `ReportingServiceTests` end to end.

## 2. Manager
- [x] 2.1 Pages quality report, rule effectiveness, review coverage; group per project; release question (D5). Verify: `ReportingPagesTests`; the release question by manual check on Windows.
- [ ] 2.2 WPF views as the design boards. Verify: CI build; manual check on Windows.
  CI build green; the views against the design boards and the release question are open for the owner on Windows.

## 3. Docs
- [x] 3.1 Decision 56, roadmap, concept, manual. Verify: review in the pull request.

## 4. Code scanning
- [x] 4.1 CodeQL notes of pull request #60 fixed instead of only resolved: background loads of the three report pages with typed lambdas instead of casts, `Apply` command without a virtual call in the constructor, thread states filtered before the loop in `ReportingService`. Verify: CodeQL check shows no open note for these files; build and tests green.
