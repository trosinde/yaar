# Tasks: publish-web-image

Work on this branch (`change/publish-web-image`), so plan and code are one pull request. `finish-yaar-deliverables` comes first: both change
`release.yml`; afterwards bring this branch up to date with `main`.

## 1. Image
- [ ] 1.1 Base images by digest, ecosystem `docker` in `dependabot.yml` (D7). Verify: end-to-end job green; Dependabot lists the ecosystem after the merge.
- [ ] 1.2 Full version on the page (D8). Verify: test in `tests/Yaar.Web.Tests` (or where the shell is tested) with `0.1.0-rc11+abc`; image built with `--build-arg VERSION=0.1.0-rc11` shows `0.1.0-rc11`.

## 2. Compose file of a release
- [ ] 2.1 Template `deploy/web/docker-compose.release.yml` and `build/web-compose.sh` (D3). Verify: new step in the end-to-end job of `ci.yml` fills it and compares both files with `docker compose config`; only `build` and `image` differ. Red when a port is changed in one file only.
- [ ] 2.2 Way without registry in CI (D4): save the image of the end-to-end job, remove it, load it, start the filled file with `--pull never`. Verify: the step is green and `/health` answers; it runs after the browser tests on its own volume.

## 3. Release
- [ ] 3.1 `release.yml`: release as draft, job `web-image` in the order of D2, rights of D5. Verify: `actionlint` without findings; review against D2 step by step; nothing is pushed before the scan.
- [ ] 3.2 The allowed names of `Test-ReleaseFiles.ps1` (change `finish-yaar-deliverables`) cover the new files; mandatory check for the three files before the draft flag goes. Verify: the last step fails when one of them is missing (try it locally with a folder).

## 4. Docs
- [ ] 4.1 Manual chapter 16, "Run the container": start from the release first (download, `.env` with name and port, `up -d`), then "Without access to ghcr.io", then "Update" with a backup of the volume before; building from source last, for developers. The line "The container itself reaches …" also names `ghcr.io` for the host. `.env.example` fits both ways. Verify: every command typed once on a computer with Docker; `ManualTests`.
- [ ] 4.2 README (In the browser), `docs/development.md` (Build a release, workflows), `docs/architecture.md`. Decision row with the next free number: registry and file, pinned Compose file, draft until the image is proven; roadmap row 15 to merged. Verify: docs check in CI.

## 5. After the merge (owner)
- [ ] 5.1 Pre-release, then make the package `yaar-web` public once (package settings on GitHub). Verify: `docker logout ghcr.io`, then `docker pull ghcr.io/trosinde/yaar-web:<version>` works.
- [ ] 5.2 Start YAAR Web from the files of the release. Verify: sign-in works and the page shows the version.
- [ ] 5.3 Ask on the server in the company network whether `ghcr.io` can be reached; if not, use the file. Verify: the way used is noted for the operator.
