# Proposal: fix-web-train-rights

## Why
Architecture review 20.12.2026, finding 9: the right to see Train asked whether a person is admin of **any** project. Somebody who administers
project A and is only a reviewer in project B saw the rules, test cases and gym results of B. Changing was refused, seeing
was not. The owner's rule is that reviewers have no Train.

## What Changes
- `CanSeeTrain` asks for the project it is about. Navigation, To do, Train and the gym page use it.

## Impact
- Code: `Permissions`, `Shell`, pages To do, Train, Rule gym. No change of data.
