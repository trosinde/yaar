# Proposal: patch-web-base-packages

## Why
The first release with YAAR Web, `v0.1.0-rc11`, stayed a draft: the scan of the image found high vulnerabilities in `busybox`, `busybox-binsh` and
`ssl_client` 1.37.0-r31 of the base image `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` (CVE-2026-140044, CVE-2026-124747, CVE-2026-38753,
CVE-2026-38754, CVE-2026-38755). Alpine has the fix (1.37.0-r35), the newest base image does not yet. The scan did what it should (change
publish-web-image, scenario "Vulnerable package"), but a release then waits for Microsoft. Owner, 20.12.2026: upgrade the packages of the base in
the image.

## What Changes
- The runtime stage of `src/Yaar.Web/Dockerfile` runs `apk upgrade --no-cache` before it adds its own packages.
- The base images stay fixed by digest; Dependabot still proposes newer ones.

## Not in this change
- Lowering the scan: severity, `only-fixed` and `fail-build` stay as they are.
- The release `v0.1.0-rc11`: its draft is deleted, the next tag is `v0.1.0-rc12`.

## Impact
- `src/Yaar.Web/Dockerfile`. The image is no longer the same for the same digest of the base: it takes what Alpine has on the day of the build.
