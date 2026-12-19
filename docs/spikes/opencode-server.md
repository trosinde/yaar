# Spike: OpenCode in the manager

Change `spike-opencode-server`. **Status: planned, nothing tried yet.** No product code. Goal: know whether the manager can
hand a prompt to the installed OpenCode, show its progress, answer its questions, and then measure the rule again.

## Start here

In a local clone on the branch `spike-opencode-server`, give this to Claude Code or OpenCode:

```text
Read CLAUDE.md, openspec/changes/spike-opencode-server (proposal, design, tasks) and docs/spikes/opencode-server.md.
Work through the tasks in order on this Windows computer. Use only a copy of demo/ in a temporary folder, never a real rule
repository. Do not change anything under src/. Never print or store a password or key, never answer a permission question
of OpenCode for me, do not stop or reconfigure my OpenCode background service without asking.
After section 1 tell me the result and wait for my OK. Fill in the answers in docs/spikes/opencode-server.md as you go, with
what you saw, not what the documentation says. Commit and push to this branch after each section.
```

## First, without any program: does OpenCode open directly?

Press Windows + R and paste one line at a time; replace the folder with one that exists. Try each with OpenCode Desktop closed, then open.

```text
opencode://open-project?directory=C%3A%5CTemp%5Cdemo
opencode://new-session?directory=C%3A%5CTemp%5Cdemo&prompt=Hello
```

| Link | Desktop closed | Desktop open |
|---|---|---|
| `open-project` ("only the folder" in Settings › OpenCode) | open | open |
| `new-session` (what the manager uses) | open | open |

## Questions

| # | Question | Answer |
|---|---|---|
| 1 | Which version do the terminal (`opencode --version`) and Desktop have, and does Desktop bring its own program file? Where? | open |
| 2 | Can a .NET program read version and address from the background service (A) and from an own `opencode serve` (B)? | open |
| 3 | How does it get the password of the background service in a supported way? | open |
| 4 | Are the YADE skills in `%USERPROFILE%\.agents\skills` found in a session that was started over the API? | open |
| 5 | Do text, steps and the end of the work arrive live? Which events are needed, and which may get lost? | open |
| 6 | Can a question for permission be shown and answered, with yes and with no? Does it ask before files outside the folder? | open |
| 7 | Can the work be stopped, and is the state right after a lost connection? | open |
| 8 | Which link opens Desktop in the right folder, with the prompt filled in? | open (table above) |
| 9 | Which settings does a user need: path, address, password, environment variables? Which of them reach Desktop, which only an OpenCode that YADE starts? | open |
| 10 | Which model does the session use, can YADE choose it, and does the API report tokens, so that the cost can be shown? | open |

## Result

Go or no-go, A or B (design D1), minimum version, and the text for `docs/decisions.md`: open.
