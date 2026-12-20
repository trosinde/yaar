# Design: add-web-webhook

## D1 Webhook

`WebhookReceiver.Read` accepts `git.pullrequest.created` and `git.pullrequest.updated` with status active and matches the
repository by `remoteUrl`, else by name against the project's code repositories. The endpoint answers 404 for an unknown
or inactive project, 401 for a wrong secret, 200 with `ignored` or `unchanged`, and 202 with `queued`. It never trusts
the commit in the call: it lists the open pull requests with the project's token.

## D2 Certificate

`CertificateStore` keeps the certificate with its key in `/data/tls/yade.pfx` and the chain in `/data/tls/chain.pem`.
The signing request is PKCS#10 with the server's RSA key, subject CN (and O, C when given) and the names as SAN. An import
compares the public key, checks the validity, writes the PFX atomically and swaps the `SslStreamCertificateContext`
that the TLS handshake callback hands to Kestrel.

## D3 Statistics

`ReviewScheduler` calls `ProjectWorkspace.CollectStats` once a day per project that has a rule folder and saved reviews.
