# Proposal: change-actions-create-prs

## Why
The workflow "Screenshots" (change-docs-automation) brings new pictures to `main` through its own pull request from
`bot/screenshots`. Its first run on `main` stopped: "GitHub Actions is not permitted to create or approve pull requests",
because the repository template sets `can_approve_pull_request_reviews: false`. The owner decided to allow it, so the
pictures follow every change without anyone opening a pull request.

## What Changes
- `build/RepositoryState.ps1`: `can_approve_pull_request_reviews = $true` ("Allow GitHub Actions to create and approve
  pull requests").
- Requirement "Actions settings match the template" of `repository-setup` changes accordingly.

## Impact
Applied by the owner with `/setup-repository` (local session with `gh` admin rights); cloud sessions cannot set it.
Risk: a workflow can now open pull requests and approve them. The ruleset "main protection" requires no approving
review (`required_approving_review_count: 0`) and keeps the required checks and the thread resolution, so an approval
by a workflow opens no way around them; default workflow permissions stay `read`, and only the screenshot job asks for
`pull-requests: write`.
