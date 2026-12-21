# Design: add-reference-rules

## D1 Two questions, two checks
| Question | Check | When | Cost |
|---|---|---|---|
| Does the model get what the rule needs? | Tests on `CaseInput`, no model | every pull request | none |
| Does the model judge it right? | Gym with real models | by hand, at the latest before a release that changed prompt, rules or cases | model calls |

The first is exact and may block a merge. The second varies from run to run, so it never blocks a pull request.

## D2 State before the change
```
### bad: foreign member added to an existing interface
- expect: finding
- line: 17
- before: src/Demo/Devices/IDeviceService.cs
  (code block: the file before)
- file: src/Demo/Devices/IDeviceService.cs
  (code block: the file after)
```
- `before` and `file` with the same path: a changed file. The diff is made by git with three lines of context, as in a review.
- `before` alone: an unchanged file. It is not in the diff; `read_file` returns it.
- `file` alone: a new file, as today.
- The name `base` is taken by pull request cases (commit id), hence `before`.
- `read_file` returns every file of the case, also outside `applies_to`. A review does the same; today a dry run answers "file not found".
- The diff comes from a git repository in a temporary folder through `ChangeDiff`, so review, pull request case and dry run share one path.

## D3 What the set covers
| Rule | Needs | Shows |
|---|---|---|
| `DESIGN-001` One interface, one concern | diff; for an extended interface the whole file | judgement and reading the changed file |
| `DESIGN-002` An interface does not show its technology | diff | plain judgement on one line |
| `DESIGN-003` One class, one responsibility | diff; for an extended class the whole file | judgement where counting would be wrong |
| `ERROR-001` A failure is not a result | diff | plain judgement, with an allowed look-alike |
| `ARCH-001` One workflow per use case | a file named under Context | reading a file outside the change |

Later, each with its own reason: a rule on a draw.io diagram (a dry run holds text only, so it needs a pull request case or a picture in the
set), a rule with a large diff.

Ids belong to the set and say nothing about rules of the same id elsewhere.

## D4 Expected view
`demo/reference/visibility.json` says per case what the model must find in the diff, what must not stand there, and which files it can read:
```json
{ "rule": "DESIGN-001", "case": "bad: foreign member added to an existing interface",
  "inDiff": ["SendReportAsync"], "notInDiff": ["WeighAsync"], "readable": { "src/Demo/Devices/IDeviceService.cs": ["WeighAsync"] } }
```
This is the point where the limits of a rule become a test: if the diff ever gets more or less context, a test turns red and somebody
decides whether that was meant.

## D5 Baseline
`demo/reference/baseline.json`: date, prompt version, hash of rules and cases, and per rule and model hits, false positives, tokens and cost.
- Worse means: a rule that passed gate 1 or gate 2 no longer passes with the same model. The script says so and ends with exit code 1.
- More tokens is a note, not a failure.
- The script uses the models of `demo/reference/yaar.json`; the owner sets them to models of his endpoint with `-Models`. No address, no key
  and no internal model name goes into the repository; `baseline.json` holds the names given with `-Label`.
- Without a baseline there is only the warning. The release stops only when a baseline exists and is out of date.
