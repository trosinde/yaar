# Design: add-gym-release

## D1 Latest result

`evaluation/results/<rule-id>/` holds the result files of `add-gym-measure`; the newest file name wins. Release and
classify read it; without one: `no measurement for <rule-id>; run yade gym measure first`. A result is stale when the
rule file or `expected-findings.md` changed after it (file times, or the git log when the file has no local changes):
`measurement is older than <file>; measure again`.

## D2 Gates

- Gate 1 as in `add-gym-measure`: every bad case hit in `ceil(0.8 × runs)` runs.
- Gate 2: no finding on any good case in any run (zero false positives).
- Model: `--model`, else the proposal of the result. A model that was not measured: `model <id> was not measured`.
- Refusal names the gate and the case: `gate 1 failed: 'bad: exception swallowed' hit 3 of 5 (needs 4)`,
  `gate 2 failed: 'good: exception logged' had a finding in 2 of 5 runs`.
- Default status: `observe`.

## D3 Classification

`yade.json`:

```json
{
  "levels": [ { "id": "L2", "label": "Convention", "definition": "Team conventions a linter cannot check.",
                "examples": ["Log every caught exception."] } ],
  "severities": [ { "id": "major", "definition": "Likely to cause a defect or hide one.",
                    "examples": ["Swallowed exception."] } ]
}
```

Missing definitions fall back to built-in English texts for L1–L4 and critical, major, minor. The similar released
rules are the up to 5 rules with status `released` or `observe` that share the most tags, then the same category
(deterministic, no embeddings). One model call (the rule's model) with the rule text, the definitions and the similar
rules returns `{"level": "...", "severity": "...", "reason": "...", "similar": ["<id>"]}`; the answer must name a
configured level and severity, otherwise the call fails. Output:

```text
DEMO-001 No silent catch
Proposal: L2 major (now: L2 major)
Reason: Team convention on error handling that hides failures when broken.
Similar: DEMO-004 (L2 minor), DEMO-003 (L3 critical)
```

## D4 Writing the rule file

Only the front matter lines of `status`, `model`, `level`, `severity` are replaced or added; everything else stays
byte for byte. The rule is loaded again afterwards and must be valid, otherwise the file is restored and the release
fails.

## D5 Commit

When `<root>` is a git work tree: `git add <rule file> <result file>` and
`git commit -m "Release <id> as <status> with <model> (gate 1 <hits>/<runs>, gate 2 0 false positives)"`. Nothing else
is staged; existing staged changes stop the release (`other changes are staged`). `--no-commit` skips it. Never push.

## D6 add-case

Appends a `###` case below the rule's `##` section (creates the section if missing) with the file content as a code
block. The name must be new for the rule. The file is read from the local disk and stays synthetic or anonymized by
the person; YADE does not check content.

## D7 Skill

`skills/yade-gym/SKILL.md` (OpenCode and Copilot CLI): steps measure → show the view → if gate 1 fails, propose rule
text changes and measure again → classify → ask the person to confirm level, severity, status → release. A false
positive in the review becomes a good case with `add-case`.
