# Tasks: add-web-client

## 1. Application layer
- [x] 1.1 `ConnectionCheckService`: repositories with the project's token, models with the project's key, nothing from the process environment (D1). Verify: `ConnectionCheckServiceTests`.
- [x] 1.2 Architecture: `Yaar.Web` references only `Yaar.Application` and builds no infrastructure. Verify: `ArchitectureTests.Web_references_only_the_application_layer`, `Web_builds_no_infrastructure`.

## 2. Web application
- [x] 2.1 Project `Yaar.Web`, data `WebDb`, Data Protection, health (D2, D3, D4). Verify: `WebAppTests.Health_answers_without_sign_in`.
- [x] 2.2 Certificate created once and reused (D5). Verify: `CertificateStoreTests`.
- [x] 2.3 First start, sign-in, lockout, one-time password, `reset-admin` (D7). Verify: `WebAppTests`, end-to-end `FirstStartTests`, `AccountTests`.
- [x] 2.4 Rights in one place, including "start a review" (D6). Verify: `PermissionsTests`.
- [x] 2.5 Users, members, projects with encrypted secrets and connection test. Verify: `ProjectStoreTests`, end-to-end `AdminTests`, `RoleTests`.
- [x] 2.6 Layout and pages after the boards of the design canvas. Verify: end-to-end tests read the pages; owner compares with the canvas.
- [x] 2.7 UI guideline: tokens only, pages listed in section 7. Verify: `WebDesignTests`.

## 3. Container and CI
- [x] 3.1 Dockerfile, Compose file, `.env.example`, health check (D10). Verify: CI job "Web end-to-end (Linux)" starts the container.
- [x] 3.2 End-to-end tests with Playwright in CI, skipped without `YAAR_WEB_URL` (D9). Verify: CI job "Web end-to-end (Linux)" green.
- [ ] 3.3 Owner runs `docker compose up -d --build` on his computer and goes through the acceptance of the concept (phase 1). Verify: owner confirms.

## 4. Docs
- [x] 4.1 Decision 81, roadmap 13a, concept, manual chapter 16, README, guideline section 7, architecture. Verify: `ManualTests`, docs check in CI.
