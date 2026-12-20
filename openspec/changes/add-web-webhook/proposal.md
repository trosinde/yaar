# Proposal: add-web-webhook

## Why

Phase 4 of YADE Web (concept `docs/konzept/yade-web-client.md`, decisions 81 and 82): on the server, a new or updated pull
request is reviewed without a click, and browsers trust the server because IT signed its certificate. Reviewers then
see results of webhook reviews, as decided by the owner on 19.12.2026.

## What Changes

- **Webhook per project**: `POST /hooks/<project>` for the Azure DevOps service hook ("Pull request created", "Pull request
  updated"), with the project's secret as header `X-YADE-Secret` or basic-auth password, compared in constant time. Only
  the pull request id and repository are read; the pull request is fetched with the project's token, and a review is
  queued ("webhook") when its current commit has none. Settings show the address, "Webhook active" and "New secret"
  (shown once, stored encrypted).
- **Certificate page** (server admins): the certificate in use (names, issuer, validity, fingerprint), "Download signing
  request (.csr)" with the key of the server, "Switch to this certificate" for the signed certificate and IT's chain: it
  must belong to the key and be valid; Kestrel uses it at the next handshake, no restart. A warning 30 days before the
  end.
- **Statistics**: once a day per project the usage of its reviews goes to the branch `yade-stats` of the rule repository
  (`StatsService.Collect`, decision 37).
- **End-to-end**: stage "webhook": wrong secret 401, unknown project 404, an unchanged pull request is not reviewed
  again; signing request downloaded, signed by a test CA, imported; CI checks that the imported certificate survives a
  restart.

## Impact

- Capability `web-client` (delta). Decision 84, roadmap 13d, manual chapter 16, guideline section 7 (certificate page).
- Board "Server-Admin · Zertifikat (Signing-Request, Import)" and the webhook section of "Projekt-Admin · Projekt-Settings".
- Kestrel takes the certificate and chain through a TLS handshake callback instead of a certificate selector.
