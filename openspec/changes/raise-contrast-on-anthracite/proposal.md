# Proposal: raise-contrast-on-anthracite

## Why

Owner request (19.12.2026): on the anthracite surfaces, fonts and everything else shown need a reasonable contrast. The measured pairs
were fine, but the list left out combinations: captions and red text on a button under the mouse (4.1 and 4.4 : 1), captions on grey
pills (4.2 : 1), button frames on cards (2.6 : 1). Syntax colours in code were lightened by a fixed share and could stay near 2 : 1.

## What Changes

- Secondary texts, red text, frames and severity marks are lighter; green and grey pill grounds a little darker.
- `tokens.json` measures 135 pairs instead of 48; a test fails when a text colour is not measured on a surface.
- Syntax colours are lightened until they have 4.5 : 1 on the marked line.
- Disabled controls at 55 % instead of 45 %.

## Impact

- Capability `ui-design`. Tokens, theme, code view, guideline sections 3 and 6, decision 75.
- Docs: not affected – the manual names no colours; the pictures are rendered after the merge.
