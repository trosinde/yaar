# Design: polish-manager-first-use

## D1 OpenCode detection
`AssistantService.Detect` keeps its injectable list of "installed program names". On Windows the list now also holds
`opencode:// link` when `Software\Classes\opencode` exists (HKCU or HKLM), the uninstall entries of the 32-bit view and
the folder names under `%LOCALAPPDATA%\Programs`. A name counts when it contains "opencode" in any case. The link is the
surest sign, because the manager opens OpenCode Desktop through it.

## D2 Update wiki commits the examples
`PublishWiki` calls `WriteExamples(root, null)` before `WriteWiki`, adds the rule files with outcome `Written` to the
paths it commits and returns the examples in `WikiPublishResult.Examples`. Only these files, the wiki folder and
`yade.json` are committed (`git commit -- <paths>`); other changes in the work tree stay untouched. Errors in
`expected-findings.md` now stop the publish with the error, as `yade rules examples` does.

## D3 Run review stays
`MainViewModel` keeps the current `RunReviewViewModel` per project (reset when the project changes). `ShowRunBar` is
true while it runs and another page is shown; `ShowRun` brings it back. `OpenRunReview` shows the running one instead
of a second form. `IReviewNavigator.ShowRun` lets the job's link open it.

## D4 Job links and order
`JobRegistry.Run(..., open)` takes an optional action; `Job.OpenCommand` runs it and the registry raises `Opened`, on
which the window closes the list. `JobRegistry.Display` is the shown order (running first, newest first), rebuilt on add,
end and clear; `Jobs` keeps the start order for the ring and the tests.

## D5 Performance log
`BusyViewModel.LoadLatest` logs per load: page type, wait text, background time, UI apply time and the counts of every
list in the result (lists of a tuple, and list properties such as `Rows`). `MainViewModel.Navigate` logs the time to
build the page and to save the settings. The window logs the time from a new page, and from the end of its load, until
the UI thread is idle (`DispatcherPriority.ContextIdle`) with the number of table rows. Source "perf", level Info, in
the existing daily log file.
