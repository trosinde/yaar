# Tasks: add-web-public-address

Work on the branch `change/add-web-public-address`, from the newest `main`. `add-web-invitation` comes after the merge.

## 1. Setting
- [ ] 1.1 Table `ServerSettings` in `WebDb` and `SchemaUpgrade` (design D1). Verify: `SchemaUpgradeTests` – database of the
  version before gets the table, users and projects unchanged.
- [ ] 1.2 Service `PublicAddress`: read, check and normalise, suggestion, "not set", audit entry (D2, D3, D9, D11). Verify:
  `PublicAddressTests` – missing scheme, upper case, port 443, IP address, `localhost`; refused `http`, path, query, user name,
  invalid host; suggestion with and without `YAAR_WEB_HOSTNAME`.

## 2. Certificate
- [ ] 2.1 Self-signed certificate again with the existing key, switched without a restart; never over a signed one (D6).
  Verify: `CertificateStoreTests` – same public key, new names, signed certificate untouched, kept after a restart.
- [ ] 2.2 Coverage check and IP addresses in the signing request (D5, D8). Verify: `CertificateStoreTests` – exact name,
  wildcard, IP address, other name; request with an IP name.
- [ ] 2.3 Import warns when the certificate does not cover the address (D7). Verify: `WebAppTests`.

## 3. Screens
- [ ] 3.1 First start: field "Public address", saved together with the account; hint about the second browser warning (D4).
  Verify: `WebAppTests` (wrong address creates no account), end-to-end test of the first start.
- [ ] 3.2 Admin › Server: card "Public address" with "Save", "Open YAAR at the new address", what to update outside YAAR, and
  "Public address is not set." Verify: `WebAppTests` – project admin and reviewer are refused; end-to-end test changes the
  address and lands on the certificate page.
- [ ] 3.3 Admin › Certificate: host name filled in from the setting, state of the coverage. Verify: end-to-end certificate test.
- [ ] 3.4 Webhook address from the setting. Verify: `WebhookTests` – address with another port than the request.
- [ ] 3.5 UI guideline: the three rows in section 7 of `docs/design/ui-guideline.md`. Verify: `WebDesignTests`.

## 4. Docs and records
- [ ] 4.1 Manual chapter 16: "Run the container", "First start", "Webhook", "Certificate" with "Change the address of the
  server"; comment in `deploy/web/.env.example`. Verify: `ManualTests`.
- [ ] 4.2 Decision row (next free number) and state of roadmap row 16o. Verify: review of the pull request.
- [ ] 4.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: update his running server, set the address, change it once and go through signing request and import.
- After the merge: `/opsx:archive`.
