# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/yaar/security/advisories/new)
("Report a vulnerability"). Please do not open a public issue.

Do not copy real tokens, API keys, repository URLs, code or review comments into the report; placeholders
are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Code signing certificate

Releases of the later tray app are signed with a self-signed certificate. Its public part will be in
`build/signing/Yaar.cer` once `build/Setup-Repository.ps1` has created it.

| Subject | Thumbprint (SHA-1) | Valid until |
|---|---|---|
| `CN=YADE` | `2771AF8C0F76EB63E953567C529C4BD5B3F5D556` | 2029-12-17 |

The certificate still carries the product's former name; the next renewal makes it `CN=YAAR`.
