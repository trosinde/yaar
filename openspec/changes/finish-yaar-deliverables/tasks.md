# Tasks: finish-yaar-deliverables

Work on this branch (`change/finish-yaar-deliverables`), so plan and code are one pull request. Do this change before `publish-web-image`: both change
`release.yml`.

## 1. Certificate (owner, `gh` with admin rights)
- [x] 1.1 Owner runs `pwsh ./build/Setup-Repository.ps1 -SigningOnly -RenewCertificate`. Verify: the output says "created <thumbprint>" and "secrets set"; `git status` shows only `build/signing/Yaar.cer`; no `.pfx` anywhere.
- [x] 1.2 `SECURITY.md`: new row with subject, thumbprint and last day; the sentence about the former name goes; the section says that the setup, the manager, the command line and their libraries are signed; the former certificate is named with its thumbprint as "used until v0.1.0-rc10". Verify: 2.2.

## 2. Checks
- [x] 2.1 `build/Test-ReleaseFiles.ps1` (D3), called in `release.yml` after "Setup (Velopack)" and the SBOM, before "Checksums and release". Verify: run it locally on the unpacked files of v0.1.0-rc10 – red because of the signer; with a file `Yade-win-Setup.exe` in the folder – red with that name; with the former `Yaar.cer` (`git show origin/main:build/signing/Yaar.cer`) and without that file – green.
- [x] 2.2 Test in `tests/Yaar.Cli.Tests`: subject of `Yaar.cer` is `CN=YAAR`, and `SECURITY.md` names its thumbprint and last day. Verify: red before 1.1 and 1.2, green after.

## 3. Docs
- [x] 3.1 `docs/development.md`: the check in "Build a release", and how to renew the certificate (D1, D2). Decision row with the next free number, roadmap row 13p to merged. Verify: review.
- [x] 3.2 Docs: not affected – nothing changes in the manager, the command line or the skills. Verify: docs check in CI.

## 4. After the merge (owner)
- [ ] 4.1 Next pre-release. Verify: Properties › Digital Signatures of the downloaded `YaarManager-win-Setup.exe` shows YAAR.
- [ ] 4.2 Delete the releases v0.0.1-rc1 to v0.1.0-rc9 on GitHub, tags stay; only when `rename-to-yaar` 4.1 is done. Verify: the page Releases shows no file `Yade-…`.
