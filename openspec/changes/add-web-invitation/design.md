# Design: add-web-invitation

## Context
- `AccountService.CreateUserAsync` makes a one-time password and sets `MustChangePassword`; it is shown once.
- No e-mail (decision 81). Who may reset whom: `AccountService.MayResetAsync`.
- `PublicAddress` (change `add-web-public-address`) answers with the address of the server, or with the address of the browser
  and "not set" on a server that has none yet.

## Goals / Non-Goals
**Goals:** a new user gets in with a link and never sees a password somebody else knows.

**Non-Goals:** e-mail; self-registration; links that several people use; an adjustable validity; links for forgotten
passwords (the one-time password stays for that); single sign-on.

## Decisions
- **D1 Token.** 32 random bytes from `RandomNumberGenerator`, base64url, address `<public address>/invite/<token>`. Table
  `Invitations`: user, SHA-256 of the token (unique, for the lookup), token encrypted with `SecretBox`, created by and at,
  expires at. At most one per user. Not the Identity reset token: its lifetime is global and it cannot be withdrawn on its own.
- **D2 Copied again.** The link can be shown again while it is open, so a changed public address or a lost message needs no new
  invitation. That is why the token is stored encrypted besides the hash. Alternative "shown once" rejected for that reason. The
  gain for an attacker is small: whoever may see it could set a one-time password as well. When the invitation ends, the row
  with the token is deleted.
- **D3 Lifetime.** 48 hours from creation, clock from `TimeProvider`. A new link replaces the old one and starts again. A change
  of the public address changes neither token nor expiry.
- **D4 Only the form uses it up.** `GET` changes nothing (chat programs open links for a preview). `POST` checks the password
  rules first; then in one transaction it deletes the invitation if it is still there and sets the password. Two posts at the
  same time: one wins. A refused password leaves the link valid.
- **D5 Account until then.** Created with rights and without a password hash; sign-in answers "User name or password is
  wrong." as for everybody. `MustChangePassword` stays false, because nobody else knows the password.
- **D6 What ends an invitation.** Used, expired, withdrawn, replaced, account locked or deleted, one-time password set, or the
  last role of a person without server admin right taken away. The page gives one answer for all of them and for an unknown token: "This link is not valid any
  more. Ask the person who invited you for a new one." – without a user name.
- **D7 Who.** Making, copying and withdrawing follow `MayResetAsync`: server admins for everybody, project admins only for people
  whose every role lies in their projects. The server checks it on every action. A link can be made only for an account that
  never had a password, so an invitation never takes over an account in use.
- **D8 The token stays out of other places.** Page with `Referrer-Policy: no-referrer` and `Cache-Control: no-store`, no
  external content; never in the application log or the audit log; after success redirect to `/`. The audit log has "invited
  <user>", "made a new invitation link for <user>", "withdrew the invitation of <user>" and "<user> accepted the invitation".
- **D9 Somebody else is signed in in this browser** (the admin tries the link): the page says "You are signed in as <name>.
  Saving signs you in as <user>." and saving replaces the session.
- **D10 No public address set**: the link uses the browser's address with the hint "Public address is not set. The link uses the
  address you have open." and, for server admins, the way to Admin › Server. For `localhost` the hint "This address works only
  on this computer."
- **D11 Preselected.** "Invitation link" is preselected, "One-time password" takes an extra click: with the link nobody but the
  person ever knows the password, and no passwords are sent around. Owner, 2026-12-22.

## Risks / Trade-offs
- [Whoever has the link first gets the account] → once, 48 hours, state in the list, withdraw; a second click by the right
  person fails and shows up. The hint on the page says to send it to the person directly.
- [Certificate not signed yet: the first thing a new user sees is a browser warning] → the card says so while the certificate
  does not fit the public address or is self-signed.
- [Expired rows] → deleted when read and by the daily clean-up.

## Migration
New table by `SchemaUpgrade`. Users with an open one-time password keep it.
