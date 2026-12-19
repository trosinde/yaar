# Proposal: add-web-client

## Why

Owner decision (18. and 19.12.2026, concept `docs/konzept/yade-web-client.md`): YADE also runs as a web application for
several projects in one Docker container, so architects and reviewers use it from the browser without installing the
manager. Phase 1 builds the frame every later phase needs: the container, HTTPS, sign-in with roles, users, projects
with their own Azure DevOps user and API key, and end-to-end tests that run in every pull request, so the owner does
not have to click through it by hand.

## What Changes

- New project `Yade.Web` (ASP.NET Core, Blazor components rendered on the server), references only `Yade.Application`
  (decision 43). New service `ConnectionCheckService` in `Yade.Application` for the connection test of a project.
- **Container**: `src/Yade.Web/Dockerfile` (SDK builds, `aspnet` runs, git inside, no root), `deploy/web/docker-compose.yml`
  with `.env.example`, one volume `/data`, health check on `/health`, command `yade-web`.
- **HTTPS**: at the first start YADE makes its own key and a self-signed certificate in `/data/tls`; Kestrel serves HTTPS
  itself, no reverse proxy. Signing request and import come with `add-web-webhook`.
- **Sign-in**: ASP.NET Core Identity on SQLite (EF Core) in `/data/yade.db`. First start page creates the first server
  admin. Sign in, sign out, change password, lock after 5 failed attempts, one-time passwords set by admins,
  `yade-web reset-admin <user>` in the container. Optional company ID (UPN) per user for later single sign-on.
- **Roles**: server admin (whole server), project admin and reviewer per project. Hidden, not greyed out; every page and
  action checks the role on the server. Only project admins (own project) and server admins may start a review by hand;
  reviewers only see results of scheduled and webhook reviews (owner, 19.12.2026). The rule is in place now, the buttons
  come with `add-web-review`.
- **Users and members**: server admins list, add, lock, unlock and reset all users and assign them to any project; project
  admins add people to their own project only.
- **Projects**: server admins create and delete; project admins edit settings of their project: Azure DevOps URL,
  technical user and PAT, rules repository and branch, code repositories, model endpoint and the project's own API key.
  PAT and key are encrypted with ASP.NET Data Protection; "Test connection" checks repositories and lists the models.
- **Layout**: Night Ops look and navigation of the manager (activity bar To do, Review, Train, Reporting, Admin, Account;
  header with project, search and user; status bar). Pages of later phases show "Comes with …".
- **End-to-end tests**: project `tests/Yade.Web.EndToEnd` with Playwright; CI job "Web end-to-end (Linux)" builds the
  image, starts it with Docker Compose and runs the tests in Chromium against `https://localhost:8443`.

## Impact

- New capability `web-client`. Decision 81, roadmap 13a, concept `docs/konzept/yade-web-client.md`.
- Screens follow the design canvas "YADE Web-Client – UI-Design", page "Web · Night Ops mit Benutzerverwaltung", boards
  "Zugang · Anmelden", "Zugang · erster Start", "Arbeiten · Mein Konto", "Server-Admin · Server und Last je Projekt",
  "Server-Admin · Alle Benutzer", "Server-Admin · Benutzer anlegen", "Projekt-Admin · Mitglieder des eigenen Projekts",
  "Projekt-Admin · Projekt-Settings", "Rollen · wer sieht was". Colours from `docs/design/tokens.json` (decision 74).
- New packages: Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.EntityFrameworkCore.Sqlite (Yade.Web only),
  Microsoft.Playwright (end-to-end tests only), Microsoft.AspNetCore.Mvc.Testing (web tests only).
- CI: new job on Linux; the Windows job builds and tests `Yade.Web` too.
- Manager, command line and skills are not changed. New manual chapter 16 "The web client" and README section.
