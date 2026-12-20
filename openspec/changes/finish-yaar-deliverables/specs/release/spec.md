# release

## ADDED Requirements

### Requirement: Every deliverable carries the product name
Every file of a release SHALL start with `yaar-`, `Yaar-` or `YaarManager-`, except the files whose names Velopack or the checksums fix:
`RELEASES`, `releases.win.json`, `assets.win.json` and `SHA256SUMS.txt`. The release SHALL stop before publishing when another name is found.

#### Scenario: File with another name
- **WHEN** the release folder holds `Yade-win-Setup.exe`
- **THEN** the workflow fails, names the file and creates no release

### Requirement: Signed as YAAR
A signed release SHALL be signed with the certificate whose public part is `build/signing/Yaar.cer`, with the subject `CN=YAAR`. The release
SHALL stop before publishing when the setup, `YaarManager.exe`, `yaar.exe` or a `Yaar.*.dll` has another signer or none.

#### Scenario: Secret and public part do not match
- **WHEN** the signing secret was renewed and `build/signing/Yaar.cer` is still the former certificate
- **THEN** the workflow fails with both thumbprints and creates no release

#### Scenario: Pre-release without a certificate
- **WHEN** a tag with "-" is released and the signing secret is missing
- **THEN** the names are checked, the missing signature is a warning and the pre-release is created

#### Scenario: Thumbprint in the security policy
- **WHEN** `build/signing/Yaar.cer` changes and `SECURITY.md` does not name its subject, thumbprint and last day
- **THEN** a test fails in the pull request
