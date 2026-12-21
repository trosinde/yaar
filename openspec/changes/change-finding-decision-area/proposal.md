# Proposal: change-finding-decision-area

## Why
Owner test 2026-12-21, page "Going through findings":

- The only field in sight, "Reason to post or skip (optional)", is a narrow drop-down. It looks like the place for the
  comment on a wrong finding, and nobody sees that it takes free text. The large field "Why is this finding wrong?" exists,
  but appears only after a click on "Wrong (false positive) …".
- "Rules in this review" stands inside the card of the chosen finding, between its buttons and its message. It belongs to the
  whole review of the pull request, but reads as if it were part of the finding. With 40 and more rules it is a block of six
  lines that pushes the finding down.

## What Changes
- **Rules in this review** leaves the card of the finding. It becomes one closed line below the title of the pull request,
  above the list and the finding, with the numbers only: "Rules in this review: 9 with findings · 14 nothing found ·
  1 failed · 20 no matching file". Opened, it shows the rules in one group per outcome.
- **Your decision**: a card of its own below the finding, apart from what the model wrote. It holds a free text field over the
  full width, several lines high, and the buttons.
- **The two ready-made reasons** of the drop-down stay as small buttons that fill the field; the drop-down is gone.
- **Text typed first is not lost**: "Wrong (false positive) …" takes what is in the field over into "Why is this finding wrong?".
- The field says where the text goes: it is kept with the decision and is not posted in the pull request.
- **YAAR Web**: the one-line reason fields of a finding become text areas of several lines.

## Impact
- Capabilities `manager-review`, `web-client`.
- Code: `Yaar.Application` (`ReviewWorkflow.RulesInReview`), `Yaar.Manager.Core` (`FindingQueueViewModel`), `Yaar.Manager`
  (`FindingQueueView`), `Yaar.Web` (`Findings.razor`).
- Screen: changes `Views/FindingQueueView.xaml`, board "PRDetail"; no new screen, no new token.
- Data: none. The reason is already a text without a format; line breaks are kept.
- Not part: what is stored for a wrong finding, and the text of the posted comment.
