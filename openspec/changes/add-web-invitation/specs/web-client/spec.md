## ADDED Requirements

### Requirement: Invitation link
An admin who adds a user SHALL be able to choose "Invitation link" or "One-time password"; "Invitation link"
SHALL be preselected. With it, YAAR Web SHALL create
the account with its rights and without a password and show a link of the form `<public address>/invite/<token>` to copy. The
link SHALL work once and for 48 hours. YAAR Web SHALL NOT send it.

#### Scenario: Person gets in
- **WHEN** a server admin adds "mia" with "Invitation link", and mia opens the link and enters a new password twice
- **THEN** mia is signed in with the rights the admin gave, without changing a password again

#### Scenario: Used twice
- **WHEN** the link is opened again after the password was saved
- **THEN** the page says "This link is not valid any more. Ask the person who invited you for a new one."

#### Scenario: Too late
- **WHEN** the link is opened 48 hours after it was made
- **THEN** the page gives the same answer and no password can be set

#### Scenario: Link preview
- **WHEN** a chat program fetches the link before the person does
- **THEN** the link still works for the person

#### Scenario: Password too weak
- **WHEN** the person enters a password that does not meet the rules
- **THEN** the page says what is missing and the link stays valid

### Requirement: Open invitations
Users with an open invitation SHALL be shown as "invited, until <time>", those whose link has expired as "invitation expired".
Admins who may set a one-time password for a person SHALL be able to copy the open link again, make a new one, which ends the
old one, and withdraw it. The copied link SHALL always start with the current public address. Locking the account or setting a
one-time password SHALL end the invitation.

#### Scenario: Public address changed
- **WHEN** the public address changes while an invitation is open
- **THEN** the copied link starts with the new address and the time it ends has not changed

#### Scenario: Withdrawn
- **WHEN** an admin clicks "Withdraw invitation"
- **THEN** the link is not valid any more and the account stays without a password

#### Scenario: Person with more rights
- **WHEN** a project admin asks for the link of a person who also has a role in another project
- **THEN** the server refuses it

#### Scenario: Account in use
- **WHEN** an invitation link is asked for an account that has a password
- **THEN** the server refuses it

### Requirement: Invitation token is protected
The token SHALL be stored only as hash and encrypted, SHALL be deleted when the invitation ends, and SHALL NOT be written to
the application log or the audit log. The audit log SHALL show who invited whom, who withdrew an invitation and when it was
accepted.

#### Scenario: Logs
- **WHEN** a person was invited and accepted the invitation
- **THEN** the audit log has both entries, and neither it nor the application log contains the token

## MODIFIED Requirements

### Requirement: Sign-in and passwords
Users SHALL sign in with user name and password. After 5 failed attempts the account SHALL be locked for 15 minutes. A
one-time password set by an admin SHALL be changed at the next sign-in before any other page opens. An account with an open
invitation SHALL have no password and SHALL NOT be able to sign in until the person has chosen one.
`yaar-web reset-admin <user>` SHALL print a one-time password for a server admin.

#### Scenario: One-time password
- **WHEN** a user signs in with a one-time password
- **THEN** "Change password" opens and other pages lead back to it until the new password is saved

#### Scenario: Wrong password
- **WHEN** a user enters a wrong password
- **THEN** the page says "User name or password is wrong." and nothing else

#### Scenario: Invited but not accepted
- **WHEN** somebody tries to sign in as a user with an open invitation
- **THEN** the page says "User name or password is wrong." and nothing else

### Requirement: Users and members
Server admins SHALL add users with an invitation link or with a one-time password shown once, assign them to any project as
project admin or reviewer, make them server admin, lock, unlock and reset them. Project admins SHALL add people to their own
project; a new user name creates the account, with an invitation link or a one-time password. A project admin SHALL not see
other projects or the server admin option.

#### Scenario: Project admin adds a reviewer
- **WHEN** a project admin adds a new user name as "Reviewer" on "Members" with "One-time password"
- **THEN** the account exists with a one-time password, shown once, and belongs only to that project

#### Scenario: Project admin invites a reviewer
- **WHEN** a project admin adds a new user name as "Reviewer" on "Members" with "Invitation link"
- **THEN** the page shows the link to copy and the account belongs only to that project
