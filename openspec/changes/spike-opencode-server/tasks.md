# Tasks: spike-opencode-server

On the owner's computer (Windows, OpenCode installed), half a day. Stop and report when a step fails for good; do not work around.

## 1. Opening OpenCode (10 minutes, useful even without the rest)
- [ ] 1.1 Version of terminal and Desktop. Verify: question 1 in the report has both.
- [ ] 1.2 Try the links `open-project` and `new-session` from the report with Desktop closed and open. Verify: question 8 answered, one
  row per case.
- [ ] 1.3 Compare with "Open OpenCode" in Settings › OpenCode (`add-opencode-settings`). Verify: the entry of "Open with" that works is named in
  the report; when it is not "Automatic", propose a change of the default.

## 2. Connection
- [ ] 2.1 `spikes/opencode-server/`, command `info`, for the background service (A) and for an own `opencode serve` (B). Verify: prints version
  and address; a wrong password and a stopped server give a clear message, not an exception.
- [ ] 2.2 Where the password of the service comes from, without printing it. Verify: question 3 answered; output and log searched for it.

## 3. One task with the skill
- [ ] 3.1 Copy `demo/` to a temporary folder, make one rule fail gate 1. Verify: `yaar gym show` says "gate 1 failed".
- [ ] 3.2 `ask`: session in that folder, prompt "Use the skill yaar-gym-improve for rule DEMO-001 in project …", events printed live.
  Verify: the skill is used by name, text and steps arrive while it works, the end is recognised.
- [ ] 3.3 `permission`: a question of OpenCode is shown and answered from the program, once with yes and once with no. Verify: after no
  nothing ran; a file outside the folder is asked for (D2).
- [ ] 3.4 `stop` and `reconnect`. Verify: stopping ends the work; after a lost connection the state is read again without doubles.

## 4. Result
- [ ] 4.1 Answer all questions in `docs/spikes/opencode-server.md`, with go or no-go (D4) and A or B (D1). Verify: no cell says "open".
- [ ] 4.2 Decision in `docs/decisions.md` with the next free number, confirmed by the owner. Verify: owner's yes.
- [ ] 4.3 After a go: propose `add-opencode-server-settings` first, then `add-gym-assistant`. Verify: `openspec validate --all --strict`.
- [x] 4.4 Docs: not affected – no product code.
