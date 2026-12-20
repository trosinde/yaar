# Design: publish-web-image

## What a release looks like
| File | For |
|---|---|
| `yaar-web-<version>-compose.yml` | everybody who runs YAAR Web |
| `yaar-web-<version>-image.tar.gz` | servers without access to `ghcr.io` |
| `yaar-web-<version>-sbom.cdx.json` | what is in the image, Alpine packages too |
| `SHA256SUMS.txt` | also lists the three files above |

## Decisions
- **D1 Two jobs, one draft.** The Windows job does what it does today, but creates the release with `--draft`. A second job `web-image` (Linux, `needs:
  release`) adds the image and takes the draft flag off as its very last step. Nobody, not even the update check of the manager, sees a release
  without its image. When the second job fails, "Re-run failed jobs" continues with the same draft; uploads use `--clobber`.
- **D2 Order in `web-image`**, so nothing untested gets out:
  1. Build with `--build-arg VERSION=<version>` and the labels `org.opencontainers.image.source`, `.version` and `.revision`. The source label connects the
     package with the repository.
  2. Start it on a fresh volume with `deploy/web/docker-compose.yml`, `YAAR_WEB_IMAGE` and `--no-build --wait`; `/health` answers.
  3. SBOM and Grype scan of the image, failing on high and critical as for the rest of the release, but only when a fix exists (`only-fixed`): an
     Alpine package nobody has repaired yet must not block a release.
  4. `docker save | gzip`; stop when the file is 2 GiB or more, GitHub takes no bigger ones.
  5. Sign in to `ghcr.io` with `GITHUB_TOKEN`, push, read the digest from `RepoDigests`.
  6. Write the Compose file, remove the local image, start from the Compose file: this proves what users will do.
  7. Remove the image again, `docker load` the file and start it with `--pull never`: this proves the way without registry.
  8. Upload, add the checksums, check the mandatory files, take the draft flag off.
- **D3 Compose file from a template.** `deploy/web/docker-compose.release.yml` has the same service as `docker-compose.yml`, without `build:` and with
  `image: ${YAAR_WEB_IMAGE:-@IMAGE@}`. `build/web-compose.sh <image> <output>` fills it. CI compares both files with `docker compose config`, so they cannot
  drift apart. The project name stays `yaar`: the volume `yaar_yaar-data` is the same for an image built from source and one from a release, and an
  update keeps users and keys.
- **D4 Without the registry the tag counts, not the digest.** After `docker load` Docker does not reliably know the digest of the registry, so the pinned name
  `…:<version>@sha256:…` would make Compose ask the registry after all. The operator therefore sets `YAAR_WEB_IMAGE=ghcr.io/trosinde/yaar-web:<version>` in `.env`. The
  content is secured by `SHA256SUMS.txt`. Step 7 of D2 tests exactly this.
- **D5 Rights.** `packages: write` and `contents: write` only in the job `web-image`; the Windows job gets no right to packages.
- **D6 The package has to be made public once.** GitHub creates a new package as private, also in a public repository; the owner changes it once in the package
  settings after the first release (task 5.1). Until then servers cannot fetch it without signing in, the file on the release works.
- **D7 Base images by digest**: `FROM …:10.0@sha256:…` for both stages, plus the ecosystem `docker` for `/src/Yaar.Web` in `dependabot.yml`, so security fixes
  arrive as pull requests.
- **D8 Version.** `Shell.razor` shows the informational version without the part after `+`, so a release candidate is visible as such.

## Risk
- The job runs for the first time with a real tag. So the first one is a pre-release, and the script of D3 and the way of D2 step 7 already run in the end-to-end job
  of every pull request.
