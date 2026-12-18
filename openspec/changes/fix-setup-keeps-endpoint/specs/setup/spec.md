## ADDED Requirements

### Requirement: Changing the model source keeps the endpoint
Choosing GitHub Copilot alone in `yade setup` SHALL keep the endpoint URL in the model settings, switched off, and
choosing the endpoint or both again SHALL use it without asking for the URL.

#### Scenario: Copilot only, then both again
- **WHEN** an endpoint is set up and the owner chooses source 2, later source 3
- **THEN** after 2 only Copilot models are offered and the URL is still in `models.json`; after 3 the endpoint's
  models are offered again with the same URL
