# Design: add-rule-improvement

## D1 show
Reads the saved review (`ReviewStore`), checks out the source commit through the repository cache (same lease as the
review) and prints per finding:

```
### [1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.
Fix: Log it.
```
followed by a code block with `--context` lines (default 3, at most 50) before and after; the finding line starts with
`>>`, every line shows its number. A path outside the working copy or a missing file prints a note instead of code.
Nothing is sent to Azure DevOps.

## D2 missed
`missed <root> --pr --rule --file [--line]` adds a pull request case with `expect: finding` (same block as
false-positive, name `bad: missed in pull request <id> <file>:<line>`). The rule must exist in the rule folder.

## D3 No posting in development
The skill never runs `apply`. The command itself still allows `apply` for any status (decision 29): a hard block would
also stop the owner's deliberate posts; the run hint for draft rules no longer suggests apply.
