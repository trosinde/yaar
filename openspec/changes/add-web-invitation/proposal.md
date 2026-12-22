# Proposal: add-web-invitation

**Status: planned.** Needs `add-web-public-address` (merged first): the link is built from the public address of the server.

## Why
Whoever adds a user today gets a one-time password from YAAR and has to pass it on. The owner wants to pass on a link
instead: the person opens it, chooses the own password and is in. YAAR still sends no e-mail; the admin sends the link by
whatever way they like.

## What Changes
- **"Invitation link" when adding a user**, on Admin › Users › Add user and on Members, next to "One-time password". The
  invitation link is preselected. The account is created without a password, with its rights.
- **The link** works once and for 48 hours. The admin copies it; YAAR sends nothing.
- **Page "Welcome to YAAR"** behind the link: shows user name and display name, asks for the new password twice, saves it and
  signs the person in. Opening the page alone uses nothing up, so the link preview of a chat program does no harm.
- **Open invitations stay visible**: state "invited, until <time>" in the lists; admins copy the link again, make a new one or
  withdraw it. After a change of the public address the copied link has the new address, the invitation itself stays valid.
- **One-time passwords stay** for forgotten passwords and as the other way to add a user.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: users can be added with an invitation link and choose their first password themselves.

## Impact
- `src/Yaar.Web`: table `Invitations` in `Data/WebDb.cs` and `Data/SchemaUpgrade.cs`, new service `InvitationService`,
  `AccountService` (account without password; reset and lock end an invitation), new page `Pages/Invite.razor`,
  `Pages/Admin/UserNew.razor`, `UserEdit.razor`, `UsersList.razor`, `Members.razor`, `Layout/UserState.razor`.
- Screens: one new page after the board "Zugang · Anmelden"; changes on "Server-Admin · Benutzer anlegen", "Server-Admin · Alle
  Benutzer" and "Projekt-Admin · Mitglieder des eigenen Projekts" of the design canvas "YAAR Web-Client – UI-Design" (decision
  65).
- Docs: manual chapter 16 ("Users and members", "Forgotten password").
