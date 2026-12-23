# Proposal: fix-push-error-message

## Why
"Push rules" and "Update wiki" failed with "push of '<branch>' refused (pull first with Sync rules): warning: ---- SECURITY WARNING ----".
The message showed the first line of git's output, and git prints warnings first (here the SSH warning about the key exchange). The real
reason of the refusal was hidden, and "pull first" was a guess.

## What Changes
- **The message of a refused push names the reason** git gave (`error:`, `fatal:`, `remote:`, a rejected ref), not a warning before it.
- **Messages of the rule repository skip git warnings** when they show the first line of git's answer.

## Impact
- Code: `RuleRepository` (`Push`, first line of git's answer). All clients get the better message.
