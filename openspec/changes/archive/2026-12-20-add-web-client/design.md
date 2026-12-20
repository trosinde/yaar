# Design: add-web-client

## D1 Project and layers

`src/Yaar.Web` is a `Microsoft.NET.Sdk.Web` project. It references only `Yaar.Application`; the architecture tests check
the reference and that it builds no infrastructure (no `new HttpClient`, `GitRunner`, …). The connection test lives in a
new application service `ConnectionCheckService`: it builds a `YaarEnvironment` whose variables give the project's PAT
and calls `ProjectService.CheckCodeRepository` for the code and rule repositories, and opens the model endpoint with the
project's key to list the models. Nothing is read from the process environment, so projects never see each other's
secrets.

## D2 Rendering

Blazor components rendered on the server with plain HTML forms (static server rendering, enhanced navigation). Sign-in,
sign-out and password pages need the HTTP context for the cookie, so Phase 1 needs no circuit at all. Interactive
server rendering is switched on in the pipeline already; `add-web-review` uses it for live progress.

## D3 Data

`WebDb : IdentityDbContext<WebUser>` on SQLite, file `/data/yaar.db` (`YAAR_WEB_DATA`, default `/data`). Tables of
Identity plus `Projects`, `Memberships` (user, project, role) and `AuditEntries` (who did what, metadata only). The schema
is created with `EnsureCreated` in phase 1; EF Core migrations come with the first schema change, before Postgres.
`WebUser` adds `DisplayName`, `CompanyId` (UPN, for single sign-on later), `MustChangePassword`, `CreatedBy`,
`LastSignIn`.

## D4 Secrets

ASP.NET Data Protection with keys in `/data/keys`; one protector "Yaar.Web.Secrets". PAT and API key are stored only
encrypted, never shown again: the form shows "stored" and an empty field replaces it only when typed. Secrets never go to
logs or the audit table.

## D5 HTTPS

`CertificateStore` loads `/data/tls/yaar.pfx`, or creates it at the first start: RSA 3072, SHA-256, valid two years,
subject `CN=<host>`, alternative names host (`YAAR_WEB_HOSTNAME`, default the machine name), `localhost`, `127.0.0.1`.
Kestrel listens on `YAAR_WEB_PORT` (default 8443) with a certificate selector that asks the store, so `add-web-webhook`
can switch the certificate without a restart. The file is readable only by the app user.

## D6 Roles and rights

`ServerAdmin` is an Identity role. Project roles are rows in `Memberships` with `ProjectAdmin` or `Reviewer`.
`Permissions` answers every question in one place and is unit-tested: see projects (server admin all, others their
memberships), edit project settings, manage members, create and delete projects, manage all users, start a review by
hand (server admin, project admin of the project; never a reviewer), see Train. Pages check it on the server, the
navigation uses it to hide entries.

## D7 Accounts

- First start: while no user exists, every page redirects to `/setup`, which creates the server admin and signs in.
  `/setup` answers 404 once a user exists.
- One-time password: 16 characters from a generator without look-alike letters; the user must change it at the next
  sign-in (middleware sends every request to `/account/password` until done).
- Lockout: 5 failed attempts, 15 minutes. Session cookie 14 days sliding, `Secure`, `HttpOnly`, `SameSite=Lax`.
- `yaar-web reset-admin [user]` (no user: the only server admin) prints a one-time password, unlocks the account and
  writes an audit entry; it runs inside the container with access to `/data`.
- A project admin who adds an unknown user name creates the account; the account gets only this project.

## D8 Look

`wwwroot/app.css` uses only CSS variables; `wwwroot/tokens.css` defines them with the values of `docs/design/tokens.json`.
`WebDesignTests` checks that every colour of `tokens.css` equals its token, that `app.css` holds no colour literal, and
that every page is listed in section 7 of the guideline. Fonts: the token families with web fallbacks.

## D9 End-to-end tests

`tests/Yaar.Web.EndToEnd` (xunit v3, Microsoft.Playwright). Tests run only when `YAAR_WEB_URL` is set, otherwise they are
skipped, so the Windows job stays green without a container. The Linux job: build image, `docker compose up -d` with a
fresh volume, wait for `/health`, install Chromium, run the tests in order (first start → users → projects → roles →
restart keeps data), upload traces on failure. HTTPS errors are ignored only for the self-signed test certificate.

## D10 Container

Base images pinned by digest are set in the release change; phase 1 uses the `10.0` tags. Runtime image adds git and
curl (health check), user `yaar` (uid 10001), `/data` owned by it, `ENTRYPOINT ["yaar-web"]`.
