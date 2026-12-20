# Design: add-web-update-notice

## Context
- Releases carry `yaar-web-<version>-compose.yml`, `yaar-web-<version>-image.tar.gz` and `SHA256SUMS.txt`; the manual chapter
  16 "Update" has the backup and update commands (decision 108). The web shows its full version (`Shell.razor`).
- Owner, 20.12.2026: a notice with the backup command next to it, no update from the app – the Docker socket in the container
  would be root on the host. Some company networks block `ghcr.io`; GitHub itself may or may not be reachable.

## Goals / Non-Goals
**Goals:** server admins learn of a new release and have the exact commands; nothing breaks without network.

**Non-Goals:** automatic updates, Watchtower, a Docker socket, downloading the image into the container, notices for other
roles.

## Decisions
- **D1 Check in the container.** A hosted background service calls `GET https://api.github.com/repos/trosinde/yaar/releases`
  once a day (first 5 minutes after start), unauthenticated, with a timeout of 10 seconds, and keeps the result in memory and
  in `/data/update.json` (survives a restart). Alternative "the admin's browser asks GitHub" rejected: needs scripts and a
  wider content security policy, and the answer would not be checked on the server.
- **D2 Which release counts.** Not a draft; carries an asset `yaar-web-<version>-compose.yml`; prereleases only when the
  running version has a prerelease part. Versions compared by SemVer 2.0 precedence (`0.1.0-rc9` < `0.1.0-rc13` < `0.1.0`;
  numeric identifiers compared as numbers). The repository is a constant, overridable by `YAAR_UPDATE_REPOSITORY` for tests.
- **D3 Commands from one template.** The commands are built from the two versions and the volume name of the running
  container (`yaar_yaar-data` by default, from the Compose project) in one place, tested, and shown in `<pre>` blocks with a copy
  button. The manual's "Update" section uses the same steps so both stay equal.
- **D4 Off switch.** `YAAR_UPDATE_CHECK=false` in `.env`, passed through both Compose files; the end-to-end tests run with a
  fake release server.
- **D5 Look.** Status bar entry as text with the accent colour, card in the existing `card` style; no new tokens.

## Risks / Trade-offs
- [GitHub rate limit without token: 60 requests per hour per IP] → one request a day is far below.
- [A notice nobody acts on] → it stays until the version runs; no mails.
- [The check reveals the server's address to GitHub] → off switch, documented in "Before you start".
