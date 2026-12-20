# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/yaar/security/advisories/new)
("Report a vulnerability"). Please do not open a public issue.

Do not copy real tokens, API keys, repository URLs, code or review comments into the report; placeholders
are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Code signing certificate

Releases are signed with a self-signed certificate: the setup `YaarManager-win-Setup.exe`, the manager
`YaarManager.exe`, the command line `yaar.exe` and their libraries `Yaar.*.dll`. Its public part is
`build/signing/Yaar.cer`; the release stops when a file is signed with another certificate.

| Subject | Thumbprint (SHA-1) | Valid until | Use |
|---|---|---|---|
| `CN=YAAR` | `358BCB8B1F0D240706C07EA418B361D87756CD0D` | 2029-12-20 | in use |
| `CN=YADE` | `2771AF8C0F76EB63E953567C529C4BD5B3F5D556` | 2029-12-17 | used until v0.1.0-rc10 |
