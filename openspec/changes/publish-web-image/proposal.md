# Proposal: publish-web-image

**Status: planned.** Nothing is built yet; the owner implements it on his computer.

## Why
No release carries YAAR Web. `release.yml` is from the time when there was only the manager and builds on Windows alone; whoever wants YAAR Web has to
clone the repository and build the image on the server. The concept says otherwise: every release candidate brings a Compose file that names
exactly its image. Owner, 20.12.2026: publish the image in the registry of GitHub **and** attach it to the release as a file.

## What Changes
- **Image in the registry**: every release publishes `ghcr.io/trosinde/yaar-web:<version>`.
- **Image as a file**: `yaar-web-<version>-image.tar.gz` on the release, for servers that do not reach the registry.
- **Compose file**: `yaar-web-<version>-compose.yml` on the release, names exactly this image by version and digest.
- **Nothing half done**: the release stays a draft until the image was started, scanned, published and fetched again.
- Base images are fixed by digest, Dependabot proposes newer ones.
- YAAR Web shows the full version. Today it cuts `0.1.0-rc11` to `0.1.0`.
- Manual: start without the source code, start without the registry, update.

## Not in this change
- Images for ARM; the server and the end-to-end tests are x64.
- A tag `latest`: the Compose file always names its version, and an update is a decision of the operator.
- A signature of the image.

## Impact
- `.github/workflows/release.yml`, `.github/workflows/ci.yml`, `.github/dependabot.yml`, `deploy/web/`, `src/Yaar.Web/Dockerfile`, the version in
  `Shell.razor`, a script in `build/`.
- Building from source stays as it is: `deploy/web/docker-compose.yml` is also what the end-to-end tests use.
- No new secret: the workflow's own token may write packages, in the one job that needs it.
