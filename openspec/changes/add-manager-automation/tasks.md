# Tasks: add-manager-automation

## 1. Application layer
- [x] 1.1 `PostingStore` (D1). Verify: `AutomationServiceTests` (default Ask, per author, last post, round trip).
- [x] 1.2 `AutomationService` (D2): run, budget, Allow/Ask/Block, observe always Ask. Verify: `AutomationServiceTests` end to end with a local git repository, fake Azure DevOps and fake models.

## 2. Manager
- [x] 2.1 `AutomationController` (D4): run all projects as one job, tick for polling and statistics, pause, notifications. Verify: `AutomationTests` with fake scheduler, notifier and clock values.
- [x] 2.2 Settings "Automation and posting" and "Notifications" (D5), schedule through `IScheduledTasks` (D3). Verify: `AutomationTests`.
- [x] 2.3 Tray: pause and resume, state Stopped, "Run automation now". Verify: `AutomationTests`.
- [ ] 2.4 WPF: task scheduler, notifications, `--run-scheduled`, pipe message, minute timer, settings views. Verify: CI build; manual check on Windows.
  CI build green (`9795371`); manual check on Windows (task scheduler entries, balloon, `--run-scheduled`) open for the owner.

## 3. Docs
- [x] 3.1 Decision 54, roadmap, concept section 6, manual. Verify: review in the pull request.

## 4. Code scanning
- [x] 4.1 CodeQL notes of pull request #57 fixed instead of only resolved: `Select`/`Where` in the scheduled-task lookup and creation, summary on the `AutomationController` constructor. Verify: CodeQL check shows no open note for these files; build and tests green; scheduled tasks are still created and removed (manual Windows check).
