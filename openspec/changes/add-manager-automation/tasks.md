# Tasks: add-manager-automation

## 1. Application layer
- [ ] 1.1 `PostingStore` (D1). Verify: `AutomationServiceTests` (default Ask, per author, last post, round trip).
- [ ] 1.2 `AutomationService` (D2): run, budget, Allow/Ask/Block, observe always Ask. Verify: `AutomationServiceTests` end to end with a local git repository, fake Azure DevOps and fake models.

## 2. Manager
- [ ] 2.1 `AutomationController` (D4): run all projects as one job, tick for polling and statistics, pause, notifications. Verify: `AutomationTests` with fake scheduler, notifier and clock values.
- [ ] 2.2 Settings "Automation and posting" and "Notifications" (D5), schedule through `IScheduledTasks` (D3). Verify: `AutomationTests`.
- [ ] 2.3 Tray: pause and resume, state Stopped, "Run automation now". Verify: `AutomationTests`.
- [ ] 2.4 WPF: task scheduler, notifications, `--run-scheduled`, pipe message, minute timer, settings views. Verify: CI build; manual check on Windows.

## 3. Docs
- [x] 3.1 Decision 54, roadmap, concept section 6, manual. Verify: review in the pull request.
