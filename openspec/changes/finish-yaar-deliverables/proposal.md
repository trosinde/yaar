# Proposal: finish-yaar-deliverables

**Status: planned.** Nothing is built yet; the owner implements it on his computer, because only he can set the signing secrets.

## Why
`rename-to-yaar` renamed code, files and documents. A check of every file of the release v0.1.0-rc10 on 2026-12-20 shows what is left in
what users get:
- **The signature.** The certificate still has the subject `CN=YADE`, so `YaarManager-win-Setup.exe`, `YaarManager.exe`, `yaar.exe` and
  the `Yaar.*.dll` name YADE as their signer.
- **Nothing checks it.** The release looks for file names, but neither for the former name nor for who signed.
- **The texts about signing** are from the time before the manager ("the later tray app").
- **The pre-releases before rc10** offer `Yade-win-Setup.exe` next to the new setup.

File names, title, manual and SBOM of rc10 already say YAAR, and no screenshot shows the former name.

## What Changes
- The owner renews the certificate; from then on everything is signed as `CN=YAAR`.
- The release stops when a file does not carry the product name, or is signed with another certificate than `build/signing/Yaar.cer`.
- A test keeps `Yaar.cer` and the thumbprint in `SECURITY.md` together.
- `SECURITY.md` says what is signed today.
- The owner deletes the pre-releases of YADE when no computer needs them any more.

## Not in this change
- `FormerName`, `FormerData` and the manual section "You have YADE installed": they bring an installed YADE over to YAAR and stay.
- The package id `YaarManager` and the name of the setup: a new id would cut installed copies off from updates (decision 94).
- A certificate of a public authority. Windows still warns about an unknown publisher.

## Impact
- `build/signing/Yaar.cer`, `SECURITY.md`, `.github/workflows/release.yml`, a new script in `build/`, `tests/Yaar.Cli.Tests`.
- Whoever trusts the old certificate on a computer has to trust the new one. Files signed before stay validly signed.
