# Proposal: restyle-manager-night-ops

## Why
Owner review of the manager design (19.12.2026): the window works but "does not look sexy". On the design canvas the
owner compared three directions with synthetic content and chose **Night Ops**, a dark developer tool in the spirit
of VS Code. He wants it as a fixed guideline: the concept and every later change follow it, without anyone having to
point it out, and a fixed test checks every screen in every pull request.

## What Changes
- **Guideline and tokens**: `docs/design/ui-guideline.md` (layout, colours, type, shapes, components, screen list) and
  `docs/design/tokens.json` (single source of colours, fonts, font sizes, radii, tray colours). Decision 65.
- **Always applied**: `openspec/config.yaml` puts the guideline into the context of every change and adds rules for
  proposal, design, specs and tasks; `CLAUDE.md` says the same for coding agents; the spec `ui-design` lives in
  `openspec/specs/` from this change on.
- **Manager look**: `Themes/Dark.xaml` holds the Night Ops tokens and is the only colour dictionary (dark only, no
  switch with the Windows app mode; `Light.xaml` is removed). Styles: heading font, monospace labels and table
  headers, radii 8/12, accent primary buttons, key hints, pills with an info state, Allow/Ask/Block in token colours.
- **Shell**: activity bar (Work, Reporting, Settings) left of the side bar, status bar at the bottom (project,
  manager status, jobs, version and updates), search and dialogs on the scrim token.
- **Screens**: colour literals, font names, font sizes and radii outside the scales replaced by tokens; the triage
  page starts with a page title.
- **Tray**: dark "Y" on the accent tile; dots as in the tray standard.
- **Fixed test** `DesignGuidelineTests`: tokens = Dark.xaml, fonts = Styles.xaml, every XAML file per screen without
  colour literals, font names, off-scale sizes or radii and emoji, every screen listed in the guideline, every page
  with a page title, tray colours, screenshots in Night Ops. CI runs it in the test step and as its own step
  "UI guideline (all screens)".
- Screenshots: rendered with `Dark.xaml` (the workflow renders them again after the merge).

## Capabilities

### New Capabilities
- `ui-design`: the Night Ops guideline as a requirement for every screen, checked in every pull request.

### Modified Capabilities
_None._ Behaviour of the pages stays; only look and shell layout change.

## Impact
- Code: `src/Yade.Manager` (themes, styles, main window, views, tray icon, app start), `tools/Screenshots`.
- Tests: `tests/Yade.Manager.Tests/DesignGuidelineTests.cs`.
- Docs: `docs/design/`, `docs/decisions.md` (65), `docs/manual/04-the-window.md`, `CLAUDE.md`, `openspec/config.yaml`.
- CI: `.github/workflows/ci.yml` step "UI guideline (all screens)".
