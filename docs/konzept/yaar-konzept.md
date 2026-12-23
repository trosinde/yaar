# YAAR – Konzept (Entwurf)

Stand 17.12.2026 · neutrale Fassung ohne Projekt- und Firmenbezug · Quelle für alle OpenSpec-Changes

YAAR prüft Pull Requests gegen Regeln, jede Regel mit ihrem eigenen Sprachmodell. Bevor eine Regel echte PRs
prüft, wird sie im **Gym** gemessen. Drei Teile teilen einen Kern:

| | Review | Gym | Qualitätsbericht |
|---|---|---|---|
| Frage | Hält dieser PR die Regeln ein? | Ist diese Regel reif? | Wo steht die PR-Qualität im Zeitraum? |
| Wer | Entwickler:in lokal, Pipeline | Regelentwickler:in lokal | Leitung, Architektur, lokal |
| Regeln | `released` (lokal auch `observe`) | vor allem `draft` | nur `released` |
| Ergebnis | Befunde, PR-Kommentare, Gate | Trefferquote je Modell, Freigabe | Bericht, keine Kommentare |

## 1. Rahmen

- .NET 10, ein Tool-Repo: Kern `Yaar.Core`, Kommandozeile `yaar` (`Yaar.Cli`); Review und Gym kommen als Befehle
  dazu, zuletzt das Tray. Regeln liegen in eigenen Regel-Repos.
- Lokal aus OpenCode oder GitHub Copilot CLI über Skills; bei Kompromissen in der Darstellung hat OpenCode Vorrang.
  Die Pipeline ruft die Kommandozeile direkt auf.
- Modellzugang: ein API-Key, Schnittstelle im OpenAI-Format, Modelle mehrerer Anbieter (Spike bestätigt). Key aus
  Umgebungsvariable oder verschlüsselt im Windows-Speicher. Kosten rechnet das Tool selbst aus den Token
  (Schätzung, Obergrenze; Preisliste in der lokalen Konfiguration, die Schnittstelle liefert keine Preise; USD).
- Keine Projektdaten im Repo. Entwicklung mit synthetischen Daten unter `demo/`.

## 2. Regelformat (Kern)

Bestehendes Regelformat der Regel-Repos, unverändert lesbar: pro Regel eine Markdown-Datei
`rules/<kategorie>/<name>.md` mit YAML-Kopf und festem Textaufbau. YAAR ergänzt optionale Felder.

```yaml
id: API-001                  # <KATEGORIE>-<NNN>, eindeutig, nie wiederverwendet
title: Minimal API
enabled: true                # false = Regel wird übersprungen
level: L3                    # L1 Mechanisch, L2 Konvention, L3 Design, L4 Systemisch (Liste konfigurierbar)
severity: major              # critical, major, minor
tags: [api, interfaces]
sources: [https://wiki.example.local/page]
applies_to: ["**/*.cs"]      # optional, leer = alle Dateien
model: gpt-4.1-mini          # YAAR: Modell aus dem Modellkatalog
status: draft                # YAAR: draft, observe, released, deprecated
sets: [security]             # YAAR: optional
```

Textaufbau: `# <title>`, `## Objective`, `## Instructions`, `## Pass when`, `## Fail when`, `## Finding`; optional
`## Do not flag`, `## Context`.

- Fehlt `status`, gilt `draft`: fehlende Angaben heißen immer „nicht aktiv“. Bestehende Regeln ohne `status` laufen
  also erst nach einer bewussten Freigabe (`observe`, `released`). `enabled: false` mit `observe` oder `released`
  ist ein Fehler. `observe`: läuft lokal auf echten PRs, nur für die ausführende
  Person sichtbar, kommentiert nie automatisch, nicht in der Pipeline. Scharf ist erst `released`.
- `model` muss im Modellkatalog stehen; ein unbekanntes Modell ist ein Fehler, kein stiller Fallback.
- Schema und Loader sind der erste Umsetzungsschritt (Change `add-rule-format`).

## 3. Kern

| Baustein | Aufgabe |
|---|---|
| Rule Loader | Regeldateien lesen, Felder und Abschnitte prüfen |
| Model Catalog | Modellliste der Schnittstelle (`/v1/models`), Modell-IDs exakt wie geliefert, Preis aus der Konfiguration |
| Model Gateway | ein Aufruf pro Regel, erzwungenes JSON (Codeblock entfernen, gegen Schema prüfen), Token und Kosten je Aufruf |
| Read Tools | Datei lesen, draw.io-Diagramm aus PNG lesen (umgesetzt: `add-drawio-review`, Entscheidung 126), Ordner auflisten, wenn die Regel es verlangt (umgesetzt: `add-list-folder`, Entscheidung 130); Inhalte im Repo suchen (offen); sonst keine Tools |
| Repo Cache | ein Klon pro Repo und Rechner, `git fetch` inkrementell, Worktree pro Commit, Aufräumen |

## 2a. Beispiele, Wiki, Kommentar

- Jede freigegebene Regel enthält in `## Examples` ein synthetisches schlechtes und gutes Codebeispiel, kopiert aus den
  gemessenen Dry-Run-Fällen; nicht im Prompt (Entscheidung 44).
- Pro Regel eine Wiki-Seite, erzeugt ins Regel-Repo (`wiki/`), veröffentlicht als Code-Wiki; kein Upload (45).
- Review-Kommentar: Severity und Level vorne, Kurzbeschreibung, Fix, Link zur Wiki-Seite (46).

## 3a. Schichten

Kern (`Yaar.Core`) ist rein fachlich. Darüber liegt die Anwendungsschicht (`Yaar.Application`): Abläufe für Review, Gym,
Projekte, Modelle, Statistik, Cache und Setup, inklusive Verdrahtung von Modellzugang (Endpunkt, Copilot), Git, Cache
und Einstellungen. Clients – Konsole, Tray, optional Web – binden nur die Anwendungsschicht ein und machen
ausschliesslich Bedienung und Anzeige. Ein neuer Client baut keine Ablauflogik nach (Entscheidung 43).

## 4. Review

- Prüft nur den Diff gegen den Zielbranch; `applies_to` entscheidet, ob eine Regel läuft.
- Lokal in OpenCode: Skill listet die offenen PRs; dann „Regel X auf PR Y anwenden“ oder „aktive Regeln auf PR Y
  anwenden“. Keine eigene Oberfläche vor dem Tray.
- Befund beginnt mit `[severity | level]`, nennt Regel-ID (Link auf den Commit-Stand der Regel), Datei, Zeile,
  verletztes Kriterium.
- Befund spricht über die Codestelle, nicht über die Regel: zitierte Codezeile, warum genau diese Stelle verstösst,
  konkrete Änderung; die Regel selbst nur als Link. Prüfung ohne Modell (Zeile steht in der Datei, Namen aus dem Code
  kommen vor), sonst genau eine Nachfrage (Entscheidung 80).
- Lokal: Befund für Befund bestätigen oder als False Positive markieren (wird Testfall fürs Gym), dann auf
  Anweisung als PR-Kommentar unter dem eigenen Benutzer.
- Befunde mit gleicher Ursache werden nach dem Review zusammengefasst (Entscheidung 135, Change `add-finding-groups`): ein Eintrag,
  ein Entscheid, ein Kommentar, auch über Regeln hinweg. Jeder Befund bleibt gespeichert; Regeln und Messungen bleiben gültig.
- Pipeline: nur `released`, Kommentare direkt, Build rot bei `critical` und `major`.
- Geplanter Lauf (Windows-Aufgabenplanung): alle offenen PRs, PRs ohne neuen Commit überspringen, Übersicht der
  Befunde, nichts schreiben. `apply <befund-id>` trägt einzelne Befunde ein.
- Qualitätsbericht: Batch über alle PRs eines Zeitraums, nur Bericht, lokal als JSON und Markdown. Pro Regel
  Befunde, Anteil PRs, Monatstrend, auffällige PRs, Kosten. Kostenschätzung mit Bestätigung vorab.

## 5. Gym

**Regeln finden** – drei Quellen, ein Ausgang (Entwurf `draft` plus Baseline-PRs):

| Quelle | Entwurf | Baselines |
|---|---|---|
| Peer-Review-Kommentare (Reviewer, Zeitraum) | häufige Themen als Kandidaten | PRs mit dem Originalkommentar, Stand vor der Korrektur |
| Eigene Beschreibung (Freitext) | Regel im Format formuliert | Suche über alte PRs, Treffer von Hand bestätigen |
| Architekturdoku (auch draw.io-PNGs) | prüfbare Aussagen, Verweis auf Abschnitt | wie Freitext; sonst Test-PR mit eingebautem Verstoss |

Nichts wird ohne Bestätigung angelegt; Überschneidungen mit bestehenden Regeln werden angezeigt.

**Reife prüfen** – zwei Tore:

1. Messen: pro Modell mindestens 5 Läufe auf derselben Baseline (einmal aus dem Cache bereitgestellt).
2. Tor 1: mindestens 4 von 5 Treffern. Das günstigste Modell darüber wird vorgeschlagen.
3. Tor 2: Gegenprobe auf unauffälligem PR ohne Fehlalarm; frühere False Positives laufen mit.
4. Freigabe auf Anweisung als Commit im Regel-Repo; komplexe Regeln erst `observe`, später `released`. Dabei schlägt
   das Tool Level und Severity vor: Vergleich mit den Definitionen und Beispielen in `yaar.json` und mit den ähnlichsten
   freigegebenen Regeln, Begründung in einem Satz; der Mensch bestätigt oder ändert. So bleibt die Einstufung einheitlich.
5. Fällt eine Regel durch: Verbesserungsschleife am Regeltext mit dem Menschen.

Testfälle liegen im Regel-Repo in einer Datei `evaluation/expected-findings.md`: Schlechtfälle (Regel muss
anschlagen) und Gutfälle (darf nicht anschlagen). Zwei Arten: Trockenübung mit synthetischen Dateien in der Datei und
Verweis auf echte PRs (Repo, Commits, erwartete Datei und Zeile; den Code holt der Repo-Cache). Echte PRs sind kein
Muss, denn eine Regel aus Freitext hat oft noch keinen PR, aber ein Vorteil; das Ergebnis zeigt, ob welche dabei
waren. Mindestens ein Schlecht- und ein Gutfall, im Regel-Repo erhöhbar.
Verglichen wird ein festes Modell-Set aus `yaar.json` des Regel-Repos plus das Modell der Regel; `--models` ersetzt es
für einen Lauf.

Ergebnisansicht im Terminal: pro Modell fünf Kästchen (gefüllt = Treffer), Prozent, Status, Kosten, Zeit.

**Interaktionsmuster** (OpenCode / Copilot CLI): Anstoss → Vorschlag → Auswahl → Baselines bestätigen →
Entwurf anlegen → Messen. Beispiel:

```
Du  › Mich stört, dass Exceptions geschluckt werden, ohne Log.
Gym › Entwurf no-silent-catch, L2, major. Ausnahme beim Herunterfahren?
Du  › Ja.
Gym › Suche in 120 PRs der letzten 6 Monate, geschätzt 4 USD. Starten?
Du  › Ja.
Gym › 11 Treffer, einzeln zur Bestätigung … 7 bestätigt. Als draft angelegt. Messen?
```

## 6. YAAR Manager (Fat Client mit Tray)

.NET-WPF-Fenster mit Tray-Icon wie die MCP-Server des Owners, auf `Yaar.Application` (Entscheidungen 43, 48–50).
UI-Design: Artefakt „YAAR Fat Client – durchgängiges UI-Design“.
- Zwei Bereiche: **Arbeiten** (To do, Review, Trainieren, Einstellungen) für die häufigen Fälle Review und Training,
  **Reporting** (Qualitätsbericht, Regelwirkung, Review-Abdeckung) getrennt und per Einzelklick erreichbar.
- Ein Setup (Velopack) für Manager, `yaar.exe` und Skills; das Zip bleibt für Pipelines. Gemeinsamer Datenordner
  `%LOCALAPPDATA%\yaar`. OpenCode wird nicht mitinstalliert, der Manager erkennt es und verlinkt den Download.
- Diagnose-Log für Manager, Installer und Kommandozeile, eine Datei pro Tag, 30 Tage, Geheimnisse maskiert.
- Phasen: Shell und Setup (11a), Training (11b), Review (11c), Automatisierung mit geplantem Lauf, Polling und
  Allow/Ask/Block pro Benutzer (11d), Reporting (11e). Training vor Review (Entscheidung 51).
- Das Fenster bleibt bedienbar: längere Arbeit läuft im Hintergrund, Seiten zeigen eine Warteanzeige (Entscheidung 52).
- Verbindungen: API-Key und Repo-Token im Windows-Anmeldeinformationsspeicher, nur maskiert angezeigt.
- Freigabe pro Benutzer: Allow (automatisch kommentieren), Ask (vorlegen), Block (nie); lokal beim Benutzer des
  Managers. Regeln auf `observe` kommentieren nie automatisch.
- Automatik (Entscheidung 54): geplanter Lauf über die Windows-Aufgabenplanung an Werktagen und Polling, solange der
  Manager läuft; unveränderte PRs überspringen, Budget in USD pro Lauf, danach postet nur Allow und nur `released`.
  Pause im Tray, Benachrichtigung bei neuen critical/major-Befunden, Nutzungsstatistik täglich einsammeln.
- Reporting (Entscheidung 56): Qualitätsbericht (nur released, abgeschlossene PRs am letzten Merge-Stand), Regelwirkung
  aus eigenen Reviews und Triage-Entscheiden mit Marken «ready for released» und «noisy» (Schwellen in `yaar.json`
  unter `release`), Review-Abdeckung nach Reviewer-Gruppe und Pfad, ohne Rangliste nach Personen.
- Geteilte Triage (Entscheidung 85, Change `add-shared-triage`): Jeder Entscheid zu einem Befund (posted, wrong, skip)
  geht mit Grund, Person (Azure-DevOps-Name) und Zeitpunkt als eigene Datei nach `triage/` im Branch `yaar-stats`, ohne
  Code und Befundtext. Wer die Befunde eines PRs durchgeht, sieht die Entscheide der anderen; ein Entscheid passt zum
  nächstgelegenen Befund derselben Regel und Datei im selben Commit, höchstens `triage.lineTolerance` Zeilen daneben.
  Ein YAAR-Kommentar, der schon im PR steht, gilt als gepostet; nichts wird doppelt gepostet. Erst lokal, dann im
  Hintergrund geteilt; `triage.shared: false` lässt die Entscheide auf dem Rechner. YAAR Web hält dieselben Entscheide
  in seiner Datenbank.

## 7. Umsetzungsreihenfolge

Fertig (Stand 17.12.2026): Regelformat, Spike Modellschnittstelle, Modellzugang, Repo-Cache. Weiter:

1. Gym: Messen, dann Freigabe, dann Regelfindung
2. Lokaler Review (dann Qualitätsbericht und geplanter Lauf)
3. Pipeline-Anbindung
4. YAAR Manager (Phasen 11a–11e)

Details und Stand je Change: `docs/plan/roadmap.md`.

## 8. Offen

- Verhalten bei Last: Ratenlimits, Fehler 429/5xx, Wiederholung.
- Bildeingabe über die Schnittstelle (für draw.io-PNG im Gym) ungeprüft.
- Prompt-Caching und sein Einfluss auf die Kosten ungeprüft.
- draw.io-Extraktion: für Review und Gym in .NET umgesetzt (`add-drawio-review`); als Quelle für neue Regeln offen.
- Projektwissen: Ob YAAR das implizite Wissen vertrauenswürdiger Personen aus abgeschlossenen PRs erfassen und ohne Regeln im Review anwenden kann, klärt der Spike `spike-project-knowledge` (Capture und Replay, Entscheidung 137). Bis dahin wird nichts davon gebaut.
