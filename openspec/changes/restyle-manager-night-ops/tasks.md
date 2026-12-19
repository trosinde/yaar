# Tasks: restyle-manager-night-ops

## 1. Guideline, always applied
- [x] 1.1 `docs/design/ui-guideline.md` and `docs/design/tokens.json` from the chosen design (D1). Verify: review in the pull request against the canvas page "4 · Night Ops · alle Screens".
- [x] 1.2 Decision 62 in `docs/decisions.md`; roadmap row 11f. Verify: review.
- [x] 1.3 `openspec/config.yaml` context and rules, `CLAUDE.md`, spec `ui-design` in `openspec/specs/`. Verify: `npx @fission-ai/openspec@1.17.0 validate --all --strict`.

## 2. Colours and styles
- [x] 2.1 `Themes/Dark.xaml` from the tokens, `Light.xaml` and the theme switch removed (D2). Verify: `DesignGuidelineTests.Dark_theme_holds_exactly_the_colours_of_the_tokens`, CI build.
- [x] 2.2 Styles: heading font, monospace labels and headers, radii, primary hover, key hint, info pill, Allow/Ask/Block tokens (D3). Verify: `Styles_define_the_fonts_of_the_tokens`, `Screen_follows_the_guideline(Themes/Styles.xaml)`.

## 3. Shell
- [x] 3.1 Activity bar, side bar heading, status bar, scrim (D4). Verify: CI build; `Screen_follows_the_guideline(MainWindow.xaml)`; screenshots after the merge.

## 4. Screens and tray
- [x] 4.1 Colour literals, font names, sizes and radii of the views on the scales; triage page title. Verify: `Screen_follows_the_guideline` for every view, `Every_page_starts_with_a_page_title`.
- [x] 4.2 Tray icon on the accent tile (D6). Verify: `Tray_uses_the_tray_colours_of_the_tokens`.
- [x] 4.3 Screenshots tool renders with `Dark.xaml`. Verify: `Screenshots_render_with_the_night_ops_colours`.

## 5. Fixed test in every pull request
- [x] 5.1 `DesignGuidelineTests` (D5). Verify: CI test step green.
- [x] 5.2 CI step "UI guideline (all screens)". Verify: the step runs in the pull request.

## 6. Docs and acceptance
- [x] 6.1 Manual chapter 4 (activity bar, status bar, colours, tray icon). Verify: docs check in CI.
- [ ] 6.2 Owner checks the window on Windows against the canvas. Verify: manual check.
