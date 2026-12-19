# Proposal: fix-before-release

## Why

Release checklist and owner request of 19.12.2026: every picture of README and manual was compared with the manager and with its
description. Some descriptions did not fit their picture, and the pictures showed faults of the manager. Two models on the price pages
were missing in the list prices.

## What Changes

- The active area has its green bar again; it was cut off outside the button.
- Open pull requests: check boxes and the age of a pull request are no longer cut in a window of 1280 px; texts give way instead.
- Review coverage: the legend names the colours shown (green, blue) instead of "dark" and "light".
- List prices: Claude Fable 5.2 and GPT-6.3 Astra. The other prices were checked and are unchanged.
- The picture of the search shows it over "To do", as the manual says; six descriptions of pictures say what the pictures show.

## Impact

- Capability `manager-shell` (delta). Manager views, `ReferencePrices`, `tools/Screenshots`, README, manual chapters 06, 07, 08, 10.
- Boards: "Train", "Review" of the design canvas "YADE Navigation"; no new screen.
