# Proposal: lighten-to-anthracite

## Why

Owner request (19.12.2026): the interface is very black; it should be lifted to anthracite, which still goes well with the green.

## What Changes

- The surfaces go from near-black (`#0B0D12` page) to anthracite (`#282B30` page, `#212428` side bar, `#30343A` cards), neutral
  instead of blue.
- Texts, frames, pills, severity marks and the selected row get lighter in step; every pair under `contrast` still has its least ratio.
- Accent, tray icon and product icon stay.

## Impact

- Capability `ui-design`. `docs/design/tokens.json`, `Themes/Dark.xaml`, guideline section 3, decision 74. No view changes: they take
  the colours by key. The title bar follows by itself.
- Docs: not affected – the manual names no colours; the workflow "Screenshots" renders the pictures after the merge.
