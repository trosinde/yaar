# Tasks: patch-web-base-packages

## 1. Image
- [x] 1.1 `apk upgrade --no-cache` in the runtime stage of `src/Yaar.Web/Dockerfile`. Verify: image built locally, Grype with `--only-fixed --fail-on high` finds nothing; end-to-end job green.

## 2. Docs
- [x] 2.1 Decision row with the next free number. Verify: docs check in CI.

## 3. Release
- [x] 3.1 Delete the draft of `v0.1.0-rc11`, tag `v0.1.0-rc12`. Verify: job `web-image` green, release no longer a draft.
