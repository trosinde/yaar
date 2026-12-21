# Proposal: add-feedback-link

**Status: planned, not to be built yet** (owner, 2026-12-21: "vormerken, nicht umsetzen"). Built only when the owner
says so.

## Why
People who use YAAR should be able to send feedback to the owner without a separate channel. The repository is public,
so feedback arrives as GitHub issues that anyone can read.

## What Changes
- A "Feedback" entry in the YAAR Manager (and its tray menu) and in YAAR Web.
- It opens the browser on a new issue of `trosinde/yaar` with title and body filled in; the person writes the text and
  sends it with their own GitHub account. YAAR holds no token and sends nothing itself.
- Above the text box: "Public on GitHub – no project data".
- The prefilled part carries only facts that name no project (see design): YAAR version, client, Windows or container
  version, page and step.
- Optional, as a second step: "Add error details" with a redacted error report the person sees and can edit before it
  goes into the issue.

## Not in this change
- Sending without a browser or without a GitHub account.
- Uploading log files.

## Impact
- Capability `feedback` (new). Manager shell and tray, web shell, a redaction service in `Yaar.Application`.
