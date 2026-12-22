# Tasks: add-web-invitation

Work on the branch `change/add-web-invitation`, from the newest `main`, after `add-web-public-address` is merged.

## 1. Invitation
- [ ] 1.1 Table `Invitations` in `WebDb` and `SchemaUpgrade` (design D1). Verify: `SchemaUpgradeTests`.
- [ ] 1.2 `InvitationService`: make, link, replace, withdraw, look up, accept; clock from `TimeProvider` (D1–D4). Verify:
  `InvitationTests` – 48 hours to the second, used once, two accepts at the same time, weak password keeps the link, link with
  a changed public address, database holds no token in plain text.
- [ ] 1.3 Account without a password; lock, delete, one-time password and removal of the last role end the invitation (D5, D6).
  Verify: `InvitationTests`, `WebAppTests` (sign-in refused).
- [ ] 1.4 Rights as `MayResetAsync`, only accounts without a password (D7). Verify: `PermissionsTests`, `WebAppTests` with forms
  sent by hand as project admin and reviewer.
- [ ] 1.5 Expired invitations are removed by the daily clean-up. Verify: `InvitationTests`.

## 2. Screens
- [ ] 2.1 Page `/invite/<token>`, reachable without sign-in: names, password twice, "Save password and sign in", one answer for
  every invalid link, hint when somebody is signed in, headers (D4, D6, D8, D9). Verify: `WebAppTests` – `GET` changes nothing,
  headers, log without the token.
- [ ] 2.2 Add user and Members: choice "Invitation link" (preselected) or "One-time password"; card with the link, "Copy link",
  end of validity, hints of D10 and for a self-signed certificate. Verify: end-to-end test – invite, open in a second browser,
  choose the password, see the project.
- [ ] 2.3 States "invited, until …" and "invitation expired"; "Copy link", "New invitation link", "Withdraw invitation" on the user
  page and on Members. Verify: end-to-end test.
- [ ] 2.4 Existing end-to-end tests that need a one-time password choose it. Verify: job "Web end-to-end (Linux)".
- [ ] 2.5 UI guideline: `Components/Pages/Invite.razor` and the changed rows in section 7 of `docs/design/ui-guideline.md`.
  Verify: `WebDesignTests`.

## 3. Docs and records
- [ ] 3.1 Manual chapter 16: "Users and members" and "Forgotten password"; picture of the page in the workflow "Screenshots" with
  synthetic names, without a readable token. Verify: `ManualTests`.
- [ ] 3.2 Decision row (next free number) and state of roadmap row 16p. Verify: review of the pull request.
- [ ] 3.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: invite a second person from another computer, link sent by chat.
- After the merge: `/opsx:archive`.
