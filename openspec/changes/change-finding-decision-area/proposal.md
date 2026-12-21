# Proposal: change-finding-decision-area

## Why
Owner test 2026-12-21, page "Going through findings": too many fields and fold-outs, each for another case.

- **Two fields for one thing.** "Reason to post or skip" is a narrow drop-down; the comment on a wrong finding goes into another,
  large field that appears only after "Wrong (false positive) …". The user looked for one place to write a comment that the gym
  can use, and took the drop-down for it.
- **Things of the pull request stand at the finding.** "Rules in this review" is inside the card of the finding, "Report a
  missed problem" directly below its buttons. Both belong to the whole pull request, but read as part of the finding.
- **A missed problem cannot be reported where it matters most:** the form needs a finding on the page, so a pull request
  without findings has none. It also takes no comment, so the gym does not learn what was missed.
- **The same text twice.** Message and fix stand above the code and again in the fold-out "Comment as it will appear in the
  pull request", with a third fold-out "Markdown source" inside.

## What Changes
- **One comment field for every decision**: free text, several lines, full width, always there. Post, Wrong and Skip use the same
  text, and its name says so: "Comment on your decision – Post, Wrong or Skip". The drop-down with its ready-made reasons and the second card "Why is this finding wrong?" are gone.
- **The field says where the text goes**: not into the pull request – except when a posted comment is withdrawn, then the text is the
  answer "Withdrawn: …" there, and the field says so before.
- **Wrong needs the text**: with text it is stored at once; with an empty field the focus goes there and the page says why.
- **A bar for the pull request** below the title: "Rules in this review" as numbers and "Report a missed problem …". Nothing of the
  pull request stands at the finding any more.
- **Missed problem with a comment and without findings**: the form asks what the rule missed, and opens also from "Open pull
  requests" for a reviewed pull request without findings.
- **The finding once**: message, fix and code. The two fold-outs are gone; the finding is shown as it will be posted.
- **A Markdown editor for both comments**, on a decision and on a missed problem: coloured while typing, buttons for link, bold, list
  and code. Built on AvalonEdit, which the manager already has. A preview appears below the field
  as soon as the text has formatting; the stored comment is shown formatted.
- **The gym gets the comment with its lines.** Today the test case holds it pressed into one line, which would break lists and code.
- **"Improve in OpenCode" follows the links** in these comments, above all to architecture documentation: the rule is sharpened or
  corrected from what stands there, and names the page as its source. Measuring in the gym does not: there the rule has to work without help.
- **YAAR Web** the same way, with the same buttons, keys and preview in the browser, only without colours while typing: one text area per finding for all decisions, a comment for a missed problem.

After that the finding has no drop-down and no fold-out.

## Impact
- Capabilities `manager-review`, `web-client`, `gym-improve`. Skill `yaar-gym-improve`.
- Code: `Yaar.Application` (`ReviewWorkflow`, `ReviewService.Missed`, `ProjectWorkspace.Missed`), `Yaar.Manager.Core`
  (`FindingQueueViewModel`, open pull requests), `Yaar.Manager` (`FindingQueueView`, open pull requests), `Yaar.Web`
  (`Findings.razor`), `Yaar.Cli` (`review missed --comment`).
- Screen: changes `Views/FindingQueueView.xaml` (board "PRDetail") and the page "Open pull requests"; no new token.
- Data: a comment of several lines is stored with its lines in the test case (new form of the field `reason`, D8); a comment of one
  line looks as before. The comment of a missed problem goes into its file under `evaluation/feedback/`, as for a false positive. Existing files
  and decisions stay as they are.
- Not part: the text of the posted comment.
