# Design: finish-yaar-deliverables

## Decisions
- **D1 The script makes the certificate, nobody else.** `build/Setup-Repository.ps1 -SigningOnly -RenewCertificate` already uses `CN=YAAR`, makes
  the key in memory, sets both secrets through stdin and writes only `build/signing/Yaar.cer`. Never export a PFX, print it, or put it into a file,
  a chat or a pull request.
- **D2 Secrets and pull request belong together.** The secrets change at once, `Yaar.cer` only with the merge. No tag is pushed in between; if it
  happens anyway, D3 stops the release.
- **D3 One check for everything the release carries.** `build/Test-ReleaseFiles.ps1 -Folder <release> -Binaries <files> -Certificate <cer>` runs after
  packing and before the release is created:
  - Every file name starts with `yaar-`, `Yaar-` or `YaarManager-`, or is one of `RELEASES`, `releases.win.json`, `assets.win.json`,
    `SHA256SUMS.txt`. A list of allowed names also finds a wrong name nobody thought of.
  - The signer of the setup, `YaarManager.exe`, `yaar.exe` and every `Yaar.*.dll` has the thumbprint of `Yaar.cer`. Compare the signer, not the
    `Status`: a self-signed certificate is not trusted on the runner, so the status is never `Valid`.
  - Without the signing secret a pre-release stays unsigned as today; then only the names are checked and the script says so.
- **D4 The former name is not searched inside the files.** The programs contain it on purpose (`FormerName`), and so does the manual.
- **D5 Old pre-releases.** They are deleted, not renamed: their files would still be called `Yade-…`. Only the releases go, the tags stay, so
  every version can still be found in the code. Deleting cannot be undone, so the owner does it himself, after task 4.1 of `rename-to-yaar` (his installed
  YADE was updated).
