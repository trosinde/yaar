# Proposal: show-rule-filter-values

## Why

The filters Category, Status and Level in the header of the rules table are empty instead of showing "All" (seen on the
pictures of 19.12.2026). The page emptied and refilled their lists on every load, and the drop-downs lost their choice.

## What Changes

- The lists are brought up to date in place, so the choice stays; the filter keeps its value over a refresh.
- The screenshots tool checks the three drop-downs in a real window and fails when one is empty.
- The header "Measured" is no longer cut at a window width of 1280.

## Impact

- Capability `manager-train`. Manager core, rules page, `tools/Screenshots`.
- Docs: not affected – the manual already describes the filters as they work now.
