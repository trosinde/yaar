# Proposal: add-web-update-notice

**Status: implemented** on this branch (decision 116); the owner check on his computer is open. Independent of wave 2;
needs `publish-web-image` (merged, decision 108).

## Why
YAAR Web does not know that a newer release exists. Whoever runs it has to watch the releases on GitHub by hand, and an
update is a few commands on the Docker host that are easy to get wrong – above all the backup of the volume before. The
operator decides about updates (decision 108: no tag `latest`, Compose file pinned), so the app shall tell, not update itself.

## What Changes
- **Check once a day** for the newest release of `trosinde/yaar` that carries YAAR Web, from the container; prereleases are
  offered only while the running version is a prerelease. Off with `YAAR_UPDATE_CHECK=false` in `.env`; a failed check is
  quiet and retried the next day.
- **Notice for server admins only**: a line in the status bar "Update: <version>" and a card on Admin › Server with the
  version, the date, a link to the release notes and the update steps to copy in the order of the manual – download the
  Compose file, stop the old version, back up the volume while it is stopped (write-ahead log, decision 111), start the new
  one – and the variant for a host without `ghcr.io` (image file, checksum, `docker load`, `YAAR_WEB_IMAGE`).
- **No update from the app**: the container gets no Docker socket and runs no command on the host.
- Admin › Server also shows "Checked <time>" or "Could not check for updates – see the releases" with the link, so the
  operator knows when the check is off or blocked.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: server admins see when a newer release exists, with the backup and update commands to copy.

## Impact
- `src/Yaar.Application` (or `src/Yaar.Web/Services` if purely web): release check against the GitHub REST API, version
  comparison with prereleases.
- `src/Yaar.Web`: background service once a day, `Components/Layout/Shell.razor` (status bar), `Pages/Admin/ServerOverview.razor`
  (card), `.env.example` and `deploy/web/docker-compose*.yml` (variable `YAAR_UPDATE_CHECK`).
- Network: the container may reach `api.github.com` (optional); without it nothing breaks.
- Screens: status bar of the web shell and "Server-Admin · Server und Last je Projekt" of the design canvas "YAAR Web-Client –
  UI-Design"; Night Ops guideline `docs/design/ui-guideline.md` (decision 65).
- Tests: unit tests of the version comparison and the check with a fake GitHub; end-to-end test with a fake release.
- Docs: manual chapter 16 ("Before you start" network line, "Update"), README "In the browser".
