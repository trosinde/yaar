# Design: add-reference-rules

## D1 The real path, not a copy
A case becomes a git repository with two commits and is reviewed with `Reviewer`. So fetching, merge base, diff, `applies_to`, prompt and
`read_file` are the ones of a review. Only the HTTP endpoint is a stand-in: it asks for the files the case names and answers without findings.

## D2 A case
```
demo/reference/cases/<name>/
  case.json   rule, why, inDiff, notInDiff, readable
  before/     files on the target branch (missing: none)
  after/      files the pull request adds or changes
```
`notInDiff` matters as much as `inDiff`: if the diff shows more one day, somebody decides whether that was meant.

## D3 What the cases cover
| Case | Rule | Shows |
|---|---|---|
| `new-interface` | DESIGN-001 | a new file stands in the diff completely |
| `extended-interface` | DESIGN-001 | three lines of context; the rest of the file and a caller only through `read_file` |
| `files-outside-applies-to` | DESIGN-001 | changed files outside `applies_to` are not in the diff, but readable |
| `extended-class` | DESIGN-003 | the head of the class in the diff, its body through `read_file` |
| `second-workflow` | ARCH-001 | a file outside the change, named under Context |
| `technology-in-interface` | DESIGN-002 | one added line is enough |
| `hidden-failure` | ERROR-001 | removed and added lines side by side |

Diagrams in PNG files have their own tests (`ChangeDiffTests`, `ReviewerTests`).

## D4 Limit
The test shows that a file can be read and that the rule asks for it. Whether a real model then does read it depends on the model.
