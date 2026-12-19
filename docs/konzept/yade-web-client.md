# YADE – Web-Client im Docker-Container

Stand 19.12.2026 · Vorgehen mit OpenSpec, ein Change je Phase · Ergänzt `yade-konzept.md`

**UI-Design:** Design-Canvas «YADE Web-Client – UI-Design», Seite «Web · Night Ops mit Benutzerverwaltung» (19.12.2026):
Anmelden, erster Start, Review im Web-Rahmen, Mein Konto, Server, Benutzer, Benutzer anlegen, Zertifikat, Mitglieder,
Projekt-Settings, Rollenmatrix. Look und Navigation wie im Manager (Night Ops, Leiste To do · Review · Train ·
Reporting, Entscheidungen 65, 74 und 79); To do, Train, Gym, Regel-Detail und Reporting sehen aus wie dort.

Ziel: YADE als Web-Anwendung für mehrere Projekte, gekapselt mit Docker Compose. Zum Testen zuerst auf dem Rechner des
Owners, später auf einem Server im Firmennetz. Der Web-Client ist nur Bedienung und Anzeige; alle Abläufe kommen aus
`Yade.Application` (Entscheidung 43). Kein Nachbau von Logik im Web-Client.

## 1. Entschieden (Gespräche 18. und 19.12.2026)

| Thema | Entscheid |
|---|---|
| Technik | ASP.NET Core mit Blazor, .NET wie der Rest; kein zweiter Stack (kein Node/React) |
| Schichten | neues Projekt `Yade.Web`, referenziert nur `Yade.Application`; Architekturtest um `Yade.Web` erweitert |
| Modellzugang | nur API-Key, kein Copilot im Web-Client |
| API-Key | je Projekt ein eigener API-Key, damit die Kosten je Projekt abgerechnet werden können |
| Anmeldung | ASP.NET Core Identity mit Rollen von Anfang an; der erste Benutzer wird Server-Admin |
| Rollen | **Server-Admin**: Server verwalten, Last über alle Projekte sehen, alle Benutzer anlegen und beliebigen Projekten zuweisen, Projekte anlegen und löschen. **Projekt-Admin** (typischerweise Architekt:innen): Projekt einrichten, Regeln trainieren, Konten anlegen, aber nur dem eigenen Projekt zuweisen. **Reviewer**: gehen Befunde durch und bewerten Regeln bis zum Release, sehen nur zugewiesene Projekte. Entwickler:innen nutzen die App nicht; sie bekommen die Befunde als PR-Kommentar |
| Review starten | Nur Projekt-Admins (eigenes Projekt) und Server-Admins starten ein Review von Hand, weil jeder Lauf Kosten erzeugt, besonders bei schon geprüften PRs. Reviewer starten nie ein Review: Sie sehen die Ergebnisse der geplanten Läufe und der Läufe aus dem Webhook, gehen die Befunde durch und bewerten sie. Der Server lehnt einen Start durch Reviewer ab, auch wenn der Knopf umgangen wird |
| Sichtbarkeit | Reviewer sehen Train nicht, nur To do (Block Review), Review und Reporting ihrer Projekte. Fehlende Rechte blenden Einträge aus, nicht ausgegraut; der Server prüft die Rolle trotzdem bei jedem Aufruf |
| Erster Admin | Einrichtungsseite beim ersten Start, nur solange kein Benutzer existiert |
| Passwort vergessen | kein Mailversand. Projekt-Admin (eigenes Projekt) oder Server-Admin (alle) setzt ein Einmal-Passwort, die Person wählt bei der nächsten Anmeldung ein neues. Letzter Server-Admin ausgesperrt: `docker exec yade-web yade-web reset-admin <benutzer>` gibt ein Einmal-Passwort aus; geht nur mit Zugriff auf den Docker-Host. Doku empfiehlt mindestens zwei Server-Admins |
| Konten anlegen | Projekt-Admins legen neue Konten selbst an und weisen sie nur dem eigenen Projekt zu; sie sehen weder andere Projekte noch Rollen dort noch die Server-Admin-Option |
| Projekte | mehrere Projekte in einem Container; nur Server-Admins legen Projekte an und löschen sie; beim Löschen bleiben die Regeln im Regel-Repo |
| Improve (OpenCode) | bleibt vorerst draussen; Regel-Verbesserung läuft im Manager mit OpenCode, das Ergebnis kommt über das Regel-Repo in den Web-Client |
| Datenbank | SQLite im Daten-Volume, kein eigener DB-Container; Zugriff über EF Core, damit Postgres später ohne Umbau geht |
| Skalierung | Regelprüfung später als separat skalierbare Worker, gesteuert von derselben Web-App; nicht im Grundgerüst |
| Azure DevOps | pro Projekt ein eigener technischer Benutzer (PAT) für genau dieses Azure-DevOps-Projekt |
| Webhook | pro Projekt eine eigene Webhook-Adresse mit eigenem Secret (Phase 4); lokal holt der Client PRs per Knopf oder Abfrage |
| HTTPS | direkt in `yade-web` (Kestrel), kein Reverse Proxy. Beim ersten Start erzeugt YADE Schlüssel und selbstsigniertes Zertifikat im Daten-Volume. Auf dem Server: Signing-Request exportieren, von der IT signieren lassen, Zertifikat samt Kette importieren, Umschalten ohne Neustart (Phase 4). Der Schlüssel verlässt den Container nie |
| Ablage | Regeln, Gym-Ergebnisse, Statistik, Wiki bleiben im Regel-Repo; die DB hält nur Benutzer, Rollen, Projekte, Zugangsdaten, Protokoll |
| Lieferumfang | Dockerfile plus `docker-compose.yml`; jeder Release-Kandidat hängt ein Compose-File an, das genau sein Image festnagelt. Wo der Container läuft, entscheidet der Betreiber; die Voraussetzungen stehen im Handbuch |
| Tests | Ende-zu-Ende-Tests mit Playwright gegen den laufenden Container in GitHub Actions, in jedem Pull Request; kein manuelles Durchklicken als Abnahme der Grundfunktionen |

## 2. Docker-Aufbau

- `src/Yade.Web/Dockerfile`: mehrstufig (SDK baut, `aspnet` läuft), `git` im Image, Benutzer ohne Root, Befehl `yade-web`.
- `deploy/web/docker-compose.yml` mit `.env.example` (Port, Hostname). Ein Dienst `yade-web`, ein Volume `yade-data` →
  `/data`: `yade.db`, Data-Protection-Schlüssel (`/data/keys`), TLS (`/data/tls`), später Repo-Cache und Laufstatus.
- Keine Zugangsdaten im Image, in `.env` oder im Compose-File. PATs und API-Keys gibt der Admin im Web ein; sie liegen
  verschlüsselt (ASP.NET Data Protection) in der DB.
- `/health` ohne Anmeldung und ohne Inhalte; Docker-Healthcheck darauf.

## 3. Phasen

Je Phase ein OpenSpec-Change.

1. `add-web-client` – Grundgerüst: Container, HTTPS mit selbst erzeugtem Zertifikat, Identity mit den drei Rollen,
   Einrichtungsseite, Anmelden, Passwort ändern, Einmal-Passwort, `reset-admin`, Benutzer und Mitglieder, Projekte mit
   PAT und eigenem API-Key, Verbindungstest, Grundlayout mit Navigation, Ende-zu-Ende-Tests in der Pipeline. Vorbereitung
   auf Single Sign-On: Feld für die Firmenkennung (UPN), Platz für «Sign in with company account» auf der Anmeldeseite.
2. `add-web-review` – offene PRs, Review starten, Fortschritt live, Matrix, Befunde durchgehen und posten.
3. `add-web-gym` – Regeln und Gym wie im Manager, ohne «Improve in OpenCode».
4. `add-web-webhook` – Webhook je Projekt, Zertifikatsseite mit Signing-Request und Import, Statistik als geplanter Lauf.
5. später – Worker und Postgres; Single Sign-On (Abschnitt 5).

## 4. Betrieb (Kapitel im Handbuch)

- Docker mit Compose auf einem Host im Firmennetz; Start mit `docker compose up -d --build`
- Die Browser erreichen den Host per HTTPS; der Azure DevOps Server liegt im selben Netz und erreicht den Host für die
  Webhooks. Ausgehend braucht der Container den Azure DevOps Server (Git und REST) und den Modell-Endpunkt.
- fester Hostname, weil das Zertifikat daran hängt
- Volume `yade-data` sichern; ohne die Schlüssel sind PATs und API-Keys verloren
- mindestens zwei Server-Admins; Notzugang `reset-admin`

## 5. Ausbau Enterprise: Single Sign-On (nicht Phase 1)

OpenID Connect, allgemein konfigurierbar (Entra ID oder ADFS). Die IT liefert eine App-Registrierung mit Rücksprung
`https://<hostname>/signin-oidc`. Server-Admins tragen Anbieter, Client-ID und Secret unter Admin › Server › Sign-in ein.
Erste Anmeldung: YADE verknüpft per Firmenkennung (UPN) mit einem vorher angelegten Benutzer, sonst entsteht ein Konto
ohne Rechte. Rollen bleiben in YADE. Lokale Konten bleiben als Notzugang für Server-Admins, für alle anderen
abschaltbar. Nicht vorgesehen: Kerberos, Rollen komplett aus Firmengruppen.
