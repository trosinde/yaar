# Proposal: fix-gym-models-preselect

## Why
In the model step of `yaar setup` and `yaar projects add|edit`, the gym models the owner had chosen before were not
marked any more; only the default model was. The saved ids came from another model source (for example
`copilot/gpt-6.2-sol` chosen while only Copilot was on) and the list now shows the endpoint's `azure_ai/gpt-6.2-sol`;
the list marked only exact ids, and a saved model the source does not offer at all was not shown anywhere.

## What Changes
- The gym model list and the default model list mark a saved model also when the source offers it under another
  provider's id (same name, decision 33).
- Saved gym models that the source does not offer at all are named below the list ("Selected now, but not offered by
  the model source: …"); Enter keeps them, as before.
- The setup step for existing projects also prints the project's current gym models.

## Capabilities

### New Capabilities
- `model-selection`: choosing gym and default models in setup and in the project dialogue.

### Modified Capabilities
None.

## Impact
`ModelSelection`, new `ModelSelectionTests`.
