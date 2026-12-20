# Proposal: change-comment-severity-marks

## Why
In the pull request the severity of a finding is plain text inside `**[major | L2] …**`. Readers scanning a pull
request with many comments should see at a glance what is critical. Azure DevOps comments are Markdown without text
colour, but they show colour emojis (owner request).

## What Changes
- A posted finding starts with a coloured mark for its severity: 🔴 critical, 🟠 major, 🟡 minor, followed by the
  existing `**[<severity> | <level>] <rule id> <title>**`. The word stays, so the comment also reads without colour
  and stays searchable.
- The rest of the comment (description, fix, wiki link, footer) is unchanged; the command line's finding lines are
  unchanged.
- Manual chapter 8 shows the new first line and the three marks.

## Capabilities

### New Capabilities
- `comment-severity-marks`: coloured severity mark at the start of a posted finding.

### Modified Capabilities
_None._ The comment format of `change-finding-comment` keeps its parts; only the mark is put in front.

## Impact
- Code: `src/Yaar.Core/Review/Reviewer.cs` (`Comment`).
- Tests: `ReviewerTests`, `RuleDocsTests` (expected comment texts).
