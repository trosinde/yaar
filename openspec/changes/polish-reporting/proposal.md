# Proposal: polish-reporting

## Why
Small parts of the reporting design are missing (boards "Reporting · rule effectiveness", "Reporting · costs", gap list priority 3):
collecting the usage statistics from the report, the data state, active comment threads in the release checklist and the report
as a page to print. Gap A9 of the reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- Rule effectiveness: button "Collect statistics now" (as `yade stats collect`, a job), line "N usage records of this computer
  not collected yet".
- Checklist observe → released: "N threads still active · read them before you decide" after "Read comment threads", like the
  existing hint for "won't fix"; still no gate (decision 49).
- Quality report: "Export Markdown and HTML" also writes an HTML page; a PDF comes from printing it in the browser.
- Roadmap 11u, no new decision.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: new requirement "Report housekeeping".

## Impact
`StatsService.Pending`, `QualityReport.ToHtml`, readiness checks in `ReportingService`, rule effectiveness and quality report
pages (one button, one line each, existing styles), manual chapter 10.
