# YAAR UI guideline – "Night Ops"

Binding for every user interface of YAAR: the manager today, a web client later (decision 65). Every OpenSpec change
that adds or changes a screen follows this guideline, and `DesignGuidelineTests` checks the manager in every pull
request. A change that needs something the guideline does not have changes the guideline and `tokens.json` in the
same pull request – never a screen alone.

Reference design: the design canvas "YAAR Fat Client – durchgängiges UI-Design", page "4 · Night Ops · alle Screens"
(owner's choice, 19.12.2026; state of every board in its title, section 9). For the navigation the design canvas "YAAR Navigation" counts (boards Train, Review, To do;
decision 79). The tokens in [`tokens.json`](tokens.json) are the single source of colours, fonts,
sizes and radii.

## 1. Idea

A dark developer tool in the spirit of a code editor: calm dark surfaces, one bright accent for what to do next,
dense tables, monospace for everything that is an id, a path, a number or a key. The user works with the keyboard as
much as with the mouse.

- **One primary action per page**, in the accent colour. Everything else is a normal or a link button.
- **Severity is colour plus text**: a coloured square and the word or number, never colour alone.
- **Ids, paths, commits, costs and counts are monospace** (`MonoFont`).
- **No emoji, no gradients as decoration, no coloured left borders on cards.** Exception: the comment text posted to
  Azure DevOps keeps its severity marks (decision 46); that is content, not UI.

## 2. Window layout

| Part | Where | What it holds |
|---|---|---|
| Activity bar | far left, 80 px | logo tile, the areas **To do**, **Review**, **Train** and **Reporting**, at the bottom **Settings** – every area has exactly one way there; icon with its name below, the number of things waiting on it (none for 0), a thin line between To do, Review and Train, and Reporting; tooltip and automation name |
| Side bar | left, 220 px | only the pages of the chosen area below its name, with a number where one helps; in Settings the setup assistant on top and the sections below. **To do** is one page and has no side bar |
| Header | above the page, the same on every page | project picker on the left, search (Ctrl+K) in the middle, jobs ring on the right; below it a line only when something is wrong with the project |
| Page | rest | page title (`PageTitle`), lead (`Lead`), cards, tables |
| Status bar | bottom, 26 px | accent segment with the project, its target branch and rule branch, manager status, jobs, version and updates |

The title bar is the one of Windows in the window's colours (`WindowBgBrush`, text `SubtleTextBrush`).

Dialogs and the setup assistant sit on `ScrimBrush` over the window. The tray menu follows the owner's MCP tray
standard, in these colours.

## 3. Colours

Dark only, on **anthracite** instead of near-black (decision 74): neutral greys without a blue tint, so the light green stays the only
colour that calls. Surfaces get lighter towards the user: inputs and code `#1F2226`, side bar `#212428`, page `#282B30`, cards `#30343A`,
buttons `#3A3F46`. The design canvas still shows the first, darker values; `tokens.json` counts. The manager no longer follows the Windows light mode (decision 65 replaces "light and dark").

| Token | Use |
|---|---|
| `ContentBgBrush` | page background |
| `WindowBgBrush` | activity bar, side bar, status bar |
| `CardBgBrush`, `CardBorderBrush` | cards, tables, popups |
| `TextBrush`, `SubtleTextBrush`, `FaintTextBrush` | text, secondary text, captions (all ≥ 4.5:1 on cards) |
| `AccentBrush` on `OnAccentBrush` | primary button, selection bar, links, focus, progress |
| `GreenBg/Fg`, `YellowBg/Fg`, `RedBg/Fg`, `GreyBg/Fg`, `InfoBg/Fg` | pills and hints: ready / attention / problem / neutral / observe |
| `CriticalBrush`, `MajorBrush`, `MinorBrush`, `CleanBrush` | severity squares and cells: real red, yellow, grey and green; green is never the accent, so "clean" is not mistaken for a button (change fix-quality-report-rule-scope) |
| `CodeBgBrush` | code and logs |
| `ScrimBrush` | behind dialogs and search |

**Contrast** is part of the tokens: `tokens.json` lists under `contrast` which colour stands on which, with the least ratio –
4.5 : 1 for text, 3 : 1 for severity marks and input frames (WCAG 2.1). A new pair is added there, and the test calculates it.
Every text colour is measured on every surface, also under the mouse and on the selected row. Button and input frames have 3 : 1 on page and
cards. Syntax colours of the code view are not tokens; `Contrast.Readable` lightens them to 4.5 : 1 on the marked line. Disabled controls
are shown at 55 %.

No colour literal in a view: every colour is a `{DynamicResource …}` of a token. Values live only in
`Themes/Dark.xaml`, which equals `tokens.json`.

## 4. Type

| Key | Font | Use |
|---|---|---|
| `UiFont` | Segoe UI Variable Text | all text |
| `HeadingFont` | Segoe UI Variable Display | page titles and big numbers |
| `MonoFont` | Cascadia Mono, Consolas | ids, paths, commits, numbers in tables, code, key hints |
| `IconFont` | Segoe Fluent Icons | icons; no image icons in the UI. The area icons of the activity bar and the icons of the column "Shared" are line drawings (`Path`) on a 24 px grid, stroke 1.7, in the text colour; Settings is a gear with teeth, not rays. An icon that stands for a word has the word as tooltip and as automation name |

Sizes only from the scale 11 · 12 · 13 · 14 · 16 · 20 · 24 · 28 (page title 28, big numbers 24, section 16, body 14,
tables 13, captions 12, labels 11). The design canvas uses Space Grotesk, Inter and JetBrains Mono for the web; the
manager uses the Windows fonts above with the same roles.

## 5. Shapes and spacing

- Radii only 0 · 2 · 4 · 6 · 8 · 12: cards and popups 12, buttons and inputs 8, nav items 6, pills 4.
- Spacing on a 4 px grid; page padding 28, card padding 16–20, gap between cards 12–16.
- Buttons and inputs at least 32 px high, primary buttons on a page 36 px.
- A table has no fixed height: it grows with the page, or – next to buttons that must stay visible – fills the window with
  `MaxHeight` through the converter `Remaining` (height of the page area minus what stands around the table).
- A list with the chosen entry beside it fills the window: the page itself does not scroll, list and entry scroll on
  their own. Choosing an entry never moves the list.

## 6. Components

| Component | Rule |
|---|---|
| Button | `ButtonBgBrush`, border `ButtonBorderBrush`, radius 8; `Primary` in the accent; `Link` text only |
| Key hint | monospace, small border, e.g. `P` `F` `S` `K`, `Enter`, `Ctrl+K` |
| Input | text box, password box, drop-down, date picker: `InputBgBrush`, border `InputBorderBrush`, radius 8; border `AccentBrush` with the focus |
| List of an input | drop-down list and calendar: `CardBgBrush`, border `ButtonBorderBrush`, radius 12; entry under the mouse `ButtonHoverBrush`, chosen one in the accent |
| Check box, radio button | 18 px, border `FaintTextBrush`; on: accent with a dark mark |
| Tabs | text on the page with a line below; the chosen one in `TextBrush` with an accent underline |
| Scroll bar | slim thumb in `FaintTextBrush`, no track, no arrows |
| Tooltip | `ButtonBgBrush`, border `ButtonBorderBrush`, radius 6 |
| Pill | `Pill` with `Tag` Green / Yellow / Red / Grey / Info, always with a frame in the text colour |
| Status of a rule | `StatusPill`: released green, observe info, draft grey, deprecated red. In the status ladder the current status is filled, the ones before have a ✓, the ones after an outline |
| Severity | `SeverityMark` or `Marks.Text`: square in `CriticalBrush` / `MajorBrush` / `MinorBrush` plus the word. WPF shows colour emoji in grey, so marks of the core are drawn as squares |
| State of a setup step | `StepMark`: ✓ in `GreenFgBrush`, ! in `YellowFgBrush`, nothing while unknown; the reason stands next to it or in the tooltip |
| Settings section | a step of the setup assistant shows the same part as the assistant; what only the settings have stands below a line in `CardBorderBrush` (decision 71) |
| Link | `AccentBrush`, also in code and Markdown; in a table `CellLink` |
| Table | `DataGrid` style: monospace upper-case headers in `SubtleTextBrush`, rows 34 px, horizontal lines only, sorted column with ▲ ▼; a header may hold a filter or a check box; the main text column is wide (`*`) with a `MinWidth`, cut text (`CellText`) has a tooltip |
| Gym boxes | filled accent square = did what it should, red outline = ran but did not, grey dashed = skipped, yellow with × = model not reached, thin grey outline = waiting; below the boxes of a case the result in words ("0 of 5", "skipped, gate 1 failed") |
| Code | `CodeView` (AvalonEdit): `CodeBgBrush`, `MonoFont`, line numbers, hit line in `RedBgBrush`, added lines in `GreenBgBrush`; syntax colours are lightened to 4.5 : 1 on the marked line |
| Progress | jobs ring in the header, bars in the accent; never a modal wait |
| Cost chart | one stacked bar per month: execution `AccentBrush`, training `InfoFgBrush`, expected total as an outline in `SubtleTextBrush`, calls without price named in `YellowFgBrush`; a bar is a `Link` button that selects its month (change fix-costs-count-every-call) |
| Allow / Ask / Block | segmented switch: Allow accent, Ask `MajorBrush`, Block `CriticalBrush`, text `OnAccentBrush` |
| Learning buttons | a button that opens OpenCode ends in "in OpenCode" ("Find candidates in OpenCode", "Improve in OpenCode", "Add cases in OpenCode") and is a normal button, manager only; the same task without OpenCode has the short name ("Find candidates", "Improve") and runs with the project's model access in the manager and in YAAR Web (decision 118, board "Lernen · zwei Wege") |

**Back leads to the page before; no page names a fixed way back** (change add-back-navigation, decision 133). The window draws the one
Back above every page, style `Link`, as "← " and the name of the page it leads to; Alt+← and the back button of the mouse do the same.
Without a page before it nothing is shown. A view never has a button, link or text of its own that starts with "←" or says "Back" or
"Back to …". What only sounds like it is listed here with its reason; an exception that no view uses fails the test:

- Back exception: `Views/SetupAssistantView.xaml` "Back" – the step before within the assistant, not a page
- Back exception: `Views/EffectivenessView.xaml` "Back to gym" – starts a measurement of the rule, does not go back

**Every rule id and every pull request number is a link** (change add-reference-links, decision 134). A view shows them only with `RuleLink`
and `PullRequestLink`; a line YAAR wrote itself, such as the notes of "Last run", with `ReferenceTextBlock`. A rule opens in Train; a pull
request opens its review, and without a review the browser, marked with ↗. A rule that is gone is plain text with a tooltip. The number or id
is the link, not the row. Titles, messages and comments are free text and are not searched. Where an id is text on purpose, the view says
`views:Reference.Plain="…"`, in YAAR Web `data-plain="…"`, with one of these keys; a key that no view uses fails the test:

- Plain reference `title` – the title of the page about this very rule or pull request: the link would lead to itself
- Plain reference `choice` – an entry whose click chooses it: finding in the list, measurement of this window, hit of the search, review of an import

The templates of the standard controls are in `Themes/Controls.xaml`. The Windows templates paint light surfaces whatever
`Background` says, so a view never uses a standard control without a template there.

## 7. Screens

Every XAML file of the manager is listed here with the board of the design canvas it follows. A new screen is added
to this list in the same pull request; the test fails for a screen that is not listed.

| File | Board |
|---|---|
| `MainWindow.xaml` | shell: activity bar with the check-Y on the accent tile, side bar of the area, header with project, search and jobs, the one Back above the page (change add-back-navigation), status bar, jobs list (boards of "YAAR Navigation") |
| `Tray/TrayMenuWindow.xaml` | Tray menu |
| `Views/ToDoPageView.xaml` | To do (board "To do" of "YAAR Navigation") |
| `Views/PlannedPageView.xaml` | To do · no project, pages that come later |
| `Views/PullRequestsPageView.xaml` | Review · open pull requests; with a YAAR server "Sync" with the last sync, column "Shared" as an icon – cloud, cloud with arrow, person, laptop, the words in the tooltip – with "Share now" (changes add-review-results-sync, tidy-pull-request-list) |
| `Views/FindingQueueView.xaml` | Review · triage (board "PRDetail"): bar of the pull request below the title with "Rules in this review" and "Report a missed problem …" as side panels; the finding once with one comment field for Post, Wrong and Skip, no drop-down and no fold-out; a group shows its cause and every place with "Decide alone" (change add-finding-groups) (change change-finding-decision-area) |
| `Views/RunReviewView.xaml` | Review · run review |
| `Views/LastRunPageView.xaml` | Review · last run |
| `Views/RulesPageView.xaml` | Train · rules |
| `Views/RuleDetailView.xaml` | Rule detail · overview, rule text, test cases, wiki, history; "Improve" next to "Improve in OpenCode" with the proposal panel (step, diff, case, "Accept and measure again", "Reject · go to step 3", "Reject", round of 3) (change add-rule-improve) |
| `Views/ReleaseView.xaml` | part: release panel of the rule detail (board "Dialog · release as released") |
| `Views/GymPageView.xaml` | Train · gym |
| `Views/AssistantsView.xaml` | part: Settings · AI assistants: one card per assistant (Claude, GitHub Copilot, OpenCode) with command-line and desktop side, state, folder, "Set up", "Copy command", "Copy setup prompt", "Remove", "Save skills as zip" for Claude Desktop, test question (change add-assistant-setup) |
| `Views/NewRulesPageView.xaml` | Train · new rules from review comments: "Find candidates" with estimate and "Start" next to "Find candidates in OpenCode", candidates table with "Create N drafts and measure", "Add N as cases", "Skip", single comments folded (change add-comment-analysis) |
| `Views/QualityReportView.xaml` | Reporting · quality report |
| `Views/EffectivenessView.xaml` | Reporting · rule effectiveness |
| `Views/CoverageView.xaml` | Reporting · review coverage |
| `Views/CostsPageView.xaml` | Reporting · costs (boards "Reporting · Costs" and "Reporting · Rule development cost and training budget", change add-direct-push) |
| `Views/PerformancePageView.xaml` | Reporting · performance: reviews per period, rules by time with the marks "removal candidate" and "expensive" (change add-performance-reporting) |
| `Views/SetupAssistantView.xaml` | Setup · steps 1–6, the first six settings sections one after the other (decision 71); step 6 "Shared results" is optional |
| `Views/ModelSourceFormView.xaml` | part: setup step 1 and Settings › Model source |
| `Views/SourceChoice.xaml` | part: model source choice in `ModelSourceFormView` |
| `Views/ModelCheckView.xaml` | part: setup step 2 and Settings › Models |
| `Views/ProjectFormView.xaml` | part: setup step 3 and Settings › Project |
| `Views/RepositorySettingsView.xaml` | part: rule repository settings in Settings › Project |
| `Views/GymModelsView.xaml` | part: gym models and default model on the gym page, setup step 4 and Settings › Gym models |
| `Views/OpenCodeView.xaml` | part: setup step 5 and Settings › OpenCode |
| `Views/ResultsServerView.xaml` | part: setup step 6 and Settings › Shared results: address of YAAR Web, project name there, results key, "Test connection", certificate fingerprint with "Trust this certificate", "Save", "Stop sharing" (change add-review-results-sync) |
| `Views/SettingsView.xaml` | Settings · all sections |
| `Views/SettingsTransferView.xaml` | part: Settings › Export and import, cards as in the other sections (decision 88) |
| `Views/ReviewTransferView.xaml` | part: Settings › Export and import › Review results, below the settings and apart by a line: export (project, reviewed since, warning about code quotes) and import with the preview new / newer / same / older / not possible (change add-review-transfer, decision 124) |
| `Views/BusyBar.xaml` | component: wait indicator of a page |
| `Views/MarkdownEditor.xaml` | component: Markdown editor for a comment on AvalonEdit – buttons Link, Bold, List, Code above, input colours and focus border, preview below while the text has formatting (change change-finding-decision-area) |
| `Views/MissedProblemPanel.xaml` | part: side panel "Report a missed problem …" on Review · triage, also of a review without findings (changes change-finding-decision-area, tidy-pull-request-list) |
| `Views/ModelAccessHint.xaml` | component: line "No model access …" with "Set up model access" on To do, Rules, Gym and Open pull requests (decision 87) |
| `Views/JobRing.xaml` | component: jobs ring |

The controls written in C# (`Views/CodeView.cs`, `Views/MarkdownView.cs`, `Views/GridTable.cs`, `Views/ReferenceLinks.cs`) take their colours and
fonts by resource key as well.

Every listed view whose board does not start with "part:" or "component:" is a page and starts with a `PageTitle`;
parts and components are shown inside a page.

### YAAR Web

The web client (change add-web-client, decision 81) follows the same guideline in the browser: `wwwroot/tokens.css` holds
the colours of `tokens.json` (eight-digit tokens turned from `#AARRGGBB` into `#RRGGBBAA`), `wwwroot/app.css` uses only
those variables, the font sizes and the radii of the scales. `WebDesignTests` checks it and that every page of
`src/Yaar.Web` is listed here. Boards: design canvas "YAAR Web-Client – UI-Design", page "Web · Night Ops mit
Benutzerverwaltung".

| File | Board |
|---|---|
| `Components/Layout/ReportingSide.razor` | side bar of Reporting: Quality, Rule effectiveness, Coverage, Costs and Performance (admins only) |
| `Components/Layout/Shell.razor` | web shell: activity bar To do, Review, Train, Reporting, Admin, Account; side bar of the area; header with project, search, jobs and the signed-in person with role; status bar, for server admins with "Update: <version>" as text in the accent colour when a newer release exists (change add-web-update-notice) |
| `Components/Layout/RuleLink.razor` | the id of a rule as a link: to Train, for people without Train to its wiki page, else text (change add-reference-links) |
| `Components/Layout/PullRequestLink.razor` | the number of a pull request as a link: to its findings, without a review to its host with ↗ (change add-reference-links) |
| `Components/Layout/CommandBlock.razor` | a command to copy: title, the command in a code block, button "Copy" |
| `Components/Pages/Setup.razor` | Zugang · erster Start, erster Server-Admin, Zertifikat erzeugt |
| `Components/Pages/Login.razor` | Zugang · Anmelden |
| `Components/Pages/Todo.razor` | To do (board "To do" of "YAAR Navigation"), blocks Review and Train with the rules ready for released; card "Today" for admins of the project |
| `Components/Pages/Review.razor` | Arbeiten · Review im Web: open pull requests, "Review selected" only for admins of the project, estimate card with "Start" before the jobs |
| `Components/Pages/LastRun.razor` | Review · last run (as in the manager); card "Group findings" with the estimate for admins |
| `Components/Pages/Findings.razor` | Review · going through findings: bar of the pull request with the rules of the review and "Report a missed problem …"; one comment text area per finding with the buttons of `comment-editor.js` and a preview; Post, Wrong (needs the comment), Skip |
| `Components/Pages/Jobs.razor` | jobs list: reviews running in the container |
| `Components/Pages/Train.razor` | Train · rules (as in the manager): next step, "ready for released", measure and "Measure untested" with estimate card, write examples and wiki pages, update, commit and push |
| `Components/Pages/NewRules.razor` | Train · New rules (board "Train · Neue Regeln · «Find candidates»"): whose comments, collect, estimate card with "Start", candidates table with "Create drafts and measure", "Add as cases", "Skip"; every step a job, admins of the project only |
| `Components/Pages/RuleGym.razor` | Train · gym of one rule: result table, readiness for released, measure with estimate card (also from "Back to gym"), release as observe or released; "Improve" with estimate card and the proposal (step, diff, case, "Accept and measure again", "Reject · go to step 3", "Reject", round of 3) (change add-rule-improve) |
| `Components/Pages/Reporting/Quality.razor` | Reporting · Quality (board NO-Report in the web frame): options in the address, cards, months and levels as bars, by rule, notable pull requests, downloads, "Review new pull requests" with estimate for admins |
| `Components/Pages/Reporting/Effectiveness.razor` | Reporting · Rule effectiveness (as in the manager): readiness of observe rules with "Release as released" and "Back to gym" for admins, table per rule, threads and statistics for admins |
| `Components/Pages/Reporting/Costs.razor` | Reporting · Costs and "Rule development" (boards of the manager in the web frame): chart per month, years, months, rules of a month, planned rules; admins only |
| `Components/Pages/Reporting/Performance.razor` | Reporting · Performance (change add-performance-reporting): reviews per period, rules by time with the marks; project admins and server admins only |
| `Components/Pages/Reporting/Coverage.razor` | Reporting · Coverage (board NO-Coverage): reviewer group, cards, months, merged without a review of the group |
| `Components/Pages/Account/MyAccount.razor` | Arbeiten · Mein Konto |
| `Components/Pages/Account/ChangePassword.razor` | Arbeiten · Mein Konto, change password |
| `Components/Pages/Admin/ServerOverview.razor` | Server-Admin · Server und Last je Projekt; card "Update available" in the existing card style with version, date, release notes and the update commands (change add-web-update-notice), the state of the update check below the container |
| `Components/Pages/Admin/UsersList.razor` | Server-Admin · Alle Benutzer |
| `Components/Pages/Admin/UserNew.razor` | Server-Admin · Benutzer anlegen |
| `Components/Pages/Admin/UserEdit.razor` | Server-Admin · Alle Benutzer, one user |
| `Components/Pages/Admin/ProjectsList.razor` | Server-Admin · Projects |
| `Components/Pages/Admin/ProjectSettings.razor` | Projekt-Admin · Projekt-Settings (Azure DevOps, API-Key, Webhook); card "Review results" below: upload of a `.yaar-reviews` file, preview table new / newer / same / older / not possible with "Import chosen pull requests" and "Cancel", download with code repository and "reviewed since" (change add-review-transfer); card "Results key for managers" with "New results key", shown once, and the certificate fingerprint (change add-review-results-sync) |
| `Components/Pages/Admin/ServerCosts.razor` | Server-Admin · costs of all projects, sum with every rule repository once |
| `Components/Pages/Admin/ServerPerformance.razor` | Server-Admin · performance of all projects, sorted by run time, link to each project's report |
| `Components/Pages/Admin/Certificate.razor` | Server-Admin · Zertifikat (Signing-Request, Import) |
| `Components/Pages/Admin/Members.razor` | Projekt-Admin · Mitglieder des eigenen Projekts |
| `Components/Pages/Denied.razor` | no access |
| `Components/Pages/NotFound.razor` | page not found |
| `Components/Pages/Error.razor` | error |

## 8. What the test checks

`tests/Yaar.Manager.Tests/DesignGuidelineTests.cs`, part of every CI run:

1. `Themes/Dark.xaml` holds exactly the colours of `tokens.json`, and `Themes/Styles.xaml` the fonts.
2. No colour literal (`#…` or a named colour) and no font name in any other XAML file.
3. Font sizes and corner radii only from the scales in `tokens.json`.
4. Every XAML file of the manager is listed in section 7, and every page view uses `PageTitle`.
5. No emoji in XAML.
6. The tray icon and the tray menu dot use the tray colours of `tokens.json`.
7. No colour literal in C# of the manager (controls such as `CodeView` and `MarkdownView` take token brushes); only
   the tray code draws with the tray colours.

8. The contrast of every pair in `tokens.json`; status and severity in tables in colour.
9. Every standard control used in a view has a template in `Themes/`, and no table has a fixed height.
10. No view has a fixed way back (section 6). `ArchitectureTests` keeps one method that shows a page, and `BackNavigationTests` opens every page of
    `NavigationMap` and every page template of `MainWindow.xaml` and goes back.
11. Ids of rules and pull requests are links (section 6), in two stages: the bindings of every XAML file, and the rendered pages with demo
    data (`tools/Screenshots --check-links`, step "Links on every page" of `ci.yml`), which also sees an id inside a composed text. YAAR Web
    has the same two stages in `WebDesignTests` and in the end-to-end tests, on every `@page`.

### Planned screens (decision 118)

Drawn, not built yet. The change that builds a screen moves its line into the tables above.

| Planned file | Board | Change |
|---|---|---|
| – | none at the moment | – |

## 9. Designs and screenshots

Designs and screenshots use synthetic data only (CLAUDE.md). New screens are designed on the canvas first, with
realistic synthetic content, then built.

So that design and software do not drift apart, the canvases say what is real:

- Every board title ends in "umgesetzt" (built) or "geplant" with the change that builds it. A pull request that builds
  a planned board changes its title to "umgesetzt" and moves its line in section 7 from "Planned screens" to the table
  of its client.
- The page "5 · Ist-Stand" of the Fat Client canvas and the page "Ist-Stand" of the web canvas show the screenshots of
  [`docs/manual/images`](../manual/images/), rendered from the real views. Where a board and a screenshot differ, the
  screenshot is the state of the software and the board is the target.
- The board "Lernen · zwei Wege (Entscheidung 118)" on the page "4 · Night Ops" lists every learning button, where it is
  and whether it is built.
