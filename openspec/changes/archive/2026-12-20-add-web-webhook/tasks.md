# Tasks: add-web-webhook

## 1. Webhook
- [x] 1.1 Reading the call, secret as header or basic auth (D1). Verify: `WebhookTests` (unit).
- [x] 1.2 Endpoint, settings with address, active, new secret. Verify: end-to-end `WebhookTests` (401, 404, unchanged).
- [ ] 1.3 Owner sets up the service hook on Azure DevOps Server and opens a pull request. Verify: owner confirms a review ran without a click.

## 2. Certificate
- [x] 2.1 Signing request, import with checks, switch without restart (D2). Verify: `CertificateStoreTests.Signed_certificate_of_the_signing_request_is_imported_and_used`, `Certificate_of_another_key_is_refused`.
- [x] 2.2 Certificate page. Verify: end-to-end `WebhookTests`; CI step "Same certificate after restart" (issuer YAAR Test CA).
- [x] 2.3 UI guideline: page listed. Verify: `WebDesignTests`.

## 3. Statistics
- [x] 3.1 Daily collection per project (D3). Verify: `StatsService` tests of the command line; code review.

## 4. Docs
- [x] 4.1 Decision 84, roadmap 13d, manual chapter 16. Verify: `ManualTests`, docs check in CI.
