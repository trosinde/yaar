# Design: add-rule-improve

Boards: "Trainieren · Regel verbessern" (Fat Client), "Train · Regel verbessern · «Improve»" (web). Skill
`yaar-gym-improve` steps 1–3 and 6. Decisions 112, 117, 118.

## Call
One call with forced JSON: `diagnosis` (overlap, too-narrow, too-broad, case, none), `overlap` (rule id), `evidence` (which
case and run), `summary`, `instructions` / `fail` / `doNotFlag` (lists or null), `case` (name, expect, file, line, code or
null). Input: the rule file, every case with its code (at most 80 lines per file, two files) and the feedback reason, the
newest result per model and case with up to two messages of wrong runs, `improvements.md`, the rule index of the category.
A section the answer gives replaces the list of that section; "Do not flag" is added before "Finding" when missing. An
overlap with a rule that does not exist is dropped.

## State
The open proposal is a JSON file in a local folder (`YAAR_IMPROVE`, else `<LocalApplicationData>/yaar/improve/<hash of the
rule folder>/`; in YAAR Web `improve/` in the project folder), never in the rule repository. A round counts when it is
accepted: one line "(YAAR Improve)" in `improvements.md`, the same file the skill writes. Rounds before the newest
measurement in which a model passed gate 1 do not count.

## Accept
Writes the text, reloads the rules and restores the file when the rule does not load; adds the case (a name already taken
gets " (2)"); appends the round with the step, the summary, what changed and gate 1 before. Nothing is committed: the
manager pushes with the rule branch, YAAR Web with "Commit and push". Then measure: the manager opens the gym, YAAR Web
shows the estimate card of the measurement, the command line prints `yaar gym measure`.

## Web
A job of kind `discovery` with the step `improve:<rule>:text|case` (one discovery step per project at a time); the page
reloads while it runs. Admins of the project only (decision 102).
