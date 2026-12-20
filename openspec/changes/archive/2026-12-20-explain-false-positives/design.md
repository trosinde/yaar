# Design: explain-false-positives

## D1 One file per decision
Adding to `expected-findings.md` would make every reviewer change the same file: two open pull requests conflict, and publishing
the local copy could take back cases of others. A new file never conflicts, and a sync already drops a local file that arrives with
the same content. The name has a hash of the content, so two people with different comments on one finding both keep theirs; the
gym counts the case once, because the name of the case is the same.

## D2 Publishing
`PublishService.Publish` as for gym results. Only new or changed files are sent, never committed ones, so a file that was deleted on the
rule branch does not come back from an old clone. The review does not wait: one job at a time, and what comes meanwhile goes with
the next one.

## D3 Comment needed
A false positive without a reason tells the gym only that the rule must be silent at one place. The reason is what improves the rule,
so "Save" stays disabled without text. "Skip" remains for findings nobody wants to explain.
