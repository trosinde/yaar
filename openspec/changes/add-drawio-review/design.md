# Design: add-drawio-review

## D1 Where the diagram is
Text chunk `mxfile` (older files `mxGraphModel`), as `tEXt`, `zTXt` or `iTXt`, URL-encoded. `zTXt` data is zlib, in older files raw
deflate. A page is XML, or Base64 of raw deflate data of the URL-encoded XML. Checked with public pictures of draw.io in the
old and new forms.

## D2 The text
```
draw.io diagram stored in this picture, as text
page [Context]
  box [Order Worker] in [Shop]
  cylinder3 [Orders]
  connection [Order Worker] -> [Orders]: writes
```
- Shapes, then connections, each sorted, so moving a box or bringing it to the front changes nothing.
- Direction from the arrow heads: `->`, `<-`, `<->`, `--`; `dashed` is named, because it often means "optional" or "planned".
- Shapes without text only when something is connected to them; lines without ends and text are decoration and are left out.
- Names in square brackets, not in quotes: the check of quotes (decision 80) takes quoted text for prose.
- At most 400 lines per picture; the rest is named by its number.

## D3 The change
One hunk per picture with the whole diagram, unchanged lines included: what else is connected with a changed box matters. When the
content is the same, there is no hunk, only git's "Binary files differ".

## D4 Findings
The number of a line exists only in the text, so a finding in a picture has no line number. The quoted line stays in the comment and
is marked in the excerpt.

## D5 Untrusted input
Pictures up to 20 MB, unpacked at most 20 MB, no DTD, no external parts. A damaged diagram gives one line that says so and never
stops the review. As with every file of a pull request the text is data for the model.
