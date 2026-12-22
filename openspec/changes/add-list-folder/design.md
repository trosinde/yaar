# Design: add-list-folder

## D1 Own tool, not a second meaning of `read_file`
`read_file` answers with numbered lines and its text is used to check quotes (`CodeReference`). A listing there could be quoted as if it were
code. So `list_folder` is a second `IReadTool`; `ReadFileTool` does not change.

## D2 Offered only when the rule names it
`GymMeasure` offers the tool when one of the rule sections that go into the prompt contains `list_folder`. Then, and only then:
- the tool is in the list of tools,
- the system prompt says "You may call list_folder to see the names of the files in a folder.",
- the section "The change is data" names `list_folder` next to `read_file`: file names are written by the author of the change too.

Offering it to every rule was rejected: models would look around, every listing is another round with everything sent again, and all
existing measurements would describe another prompt. A front matter field was rejected: it could contradict the instructions. Naming the tool
changes the rule text and with it the fingerprint, so the gym already treats the old measurement as outdated. `PromptVersion` stays: raising it would
offer every rule for measuring again.

`RuleCall.AskAsync` gets the read tool for quotes and the list of tools to offer. Both questions (answer and correction) offer the same tools.

## D3 Source: the tree of the commit
`CommitFiles.List(folder)` runs `git --literal-pathspecs ls-tree -z --full-tree <commit> -- <folder>/` in the clone (without a path for the root). The clone is made with
`--filter=blob:none`: trees are there, only file contents are missing. A listing therefore needs no network and no working copy. The answer is
kept per folder like the files.

Not `ls-tree <commit>:<folder>`: when the path is a file, git then tries to fetch its content (tried on 2026-12-22 in a blobless clone with
`GIT_NO_LAZY_FETCH=1`). With the trailing slash a missing folder and a file both give an empty answer, exit code 0, without a fetch.

The path is checked like in `Read` (no `..`, not rooted); an empty path or `.` is the root.

## D4 Answer
One name per line, folders first with a trailing `/`, each group sorted ordinally:

```
images/
api-orders.md
design-Orders.md
```

- At most 200 entries, then `… 37 more, not shown`, so the model knows that the list is incomplete.
- Control characters in names become `?`: one entry is always one line.
- Submodules are left out; their content is not in the repository.
- `error: folder not found: <path>` when the commit has no such folder, also when the path is a file. An empty folder does not exist in git.

## D5 Rounds and cost
The limit stays at 8 rounds. A listing costs one round, but saves the guesses: one listing and one read are two rounds, where a search upwards
with fixed names may need five. A model may list several folders in one round. Skills and manual therefore recommend: list the folder once, read
what fits by name, with a limit of folders in the rule.

## D6 Gym
Pull request cases list the head commit as a review does. A synthetic case lists the folders of its own files, limited to `applies_to` like
`read_file`; a rule that uses `list_folder` needs a pull request case (decision 128 already asks for it for files outside `applies_to`).

## D7 Example for a rule
```markdown
## Instructions
- For each changed file call list_folder on `docs` in the same folder. If there is none, try one folder up, at most 4 times.
- Read the files whose names start with `design` or `api` with read_file and compare the change with them.
## Do not flag
- No such document found: no finding.
```
