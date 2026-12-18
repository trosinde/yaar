# Design: default-model-in-dialog

## D1 Choice
`ModelSelection.ChooseDefault(current, catalog)`: numbered model list, current marked `*`; Enter or end of input keeps
the current value (or skips when none), a number picks a model. Written by `WriteDefault` into `yade.json`, other keys
unchanged, not committed.

## D2 Where
- Dialogue: in step 3 after the gym models, only when the model list is available; nothing is written before "Save?".
- Setup: after the first project, for every project except the one added in this run (it was asked in the dialogue).
