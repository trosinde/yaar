## ADDED Requirements

### Requirement: Screenshots of the web pages
The pictures of the pages that only YAAR Web has SHALL be rendered by the workflow "Screenshots" from the running YAAR
Web with synthetic data only, and SHALL be shown in chapter 16 of the manual. Nobody SHALL make them by hand.

#### Scenario: Change of YAAR Web merged
- **WHEN** a change of `src/Yaar.Web` is merged into `main`
- **THEN** the workflow renders `web-*.png` again and brings changed pictures to `main` through its pull request
