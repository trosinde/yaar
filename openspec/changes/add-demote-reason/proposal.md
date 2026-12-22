# Change: add-demote-reason

## Why

`yaar-rule-check` takes a rule that fails back to draft. The reason was shown in the chat only, so colleagues saw a rule on draft and
not why.

## What Changes

- `yaar gym release` with a step back takes `--reason <text>` and puts it into the commit message.
- `yaar-rule-check` commits each rule it takes back with that reason, locally. The push stays with the person.

## Impact

- Specs: gym-release, rule-check. Code: `GymRelease`, `GymService`, `GymCommand`. Skill `yaar-rule-check`. Decision 129.
