## ADDED Requirements

### Requirement: Container
YAAR Web SHALL run as one Docker container started with Docker Compose. All data SHALL live in the volume mounted at
`/data`. `/health` SHALL answer without sign-in and without content.

#### Scenario: Start and restart
- **WHEN** the operator runs `docker compose up -d` and later restarts the container
- **THEN** `/health` answers `ok` and users, projects and the certificate are still there

### Requirement: HTTPS with its own certificate
At the first start YAAR Web SHALL create a key and a self-signed certificate in `/data/tls` and serve HTTPS with it. A
later start SHALL reuse them.

#### Scenario: Same certificate after a restart
- **WHEN** the container restarts
- **THEN** the browser sees the same certificate fingerprint as before

### Requirement: First start
While no user exists, every page SHALL lead to "Create the first server admin". The account created there SHALL be a
server admin. Once a user exists the page SHALL not be reachable.

#### Scenario: First server admin
- **WHEN** the first person fills in user name and password twice and clicks "Create server admin and sign in"
- **THEN** they are signed in and see the activity bar with "Admin"

#### Scenario: Second visit
- **WHEN** someone opens `/setup` after the first user exists
- **THEN** the page is not found

### Requirement: Sign-in and passwords
Users SHALL sign in with user name and password. After 5 failed attempts the account SHALL be locked for 15 minutes. A
one-time password set by an admin SHALL be changed at the next sign-in before any other page opens.
`yaar-web reset-admin <user>` SHALL print a one-time password for a server admin.

#### Scenario: One-time password
- **WHEN** a user signs in with a one-time password
- **THEN** "Change password" opens and other pages lead back to it until the new password is saved

#### Scenario: Wrong password
- **WHEN** a user enters a wrong password
- **THEN** the page says "User name or password is wrong." and nothing else

### Requirement: Roles
A server admin SHALL see every project and manage all users and projects. A project admin SHALL edit settings and
members of their own projects only. A reviewer SHALL see only assigned projects and no Train and no Admin. Missing rights
SHALL hide an entry, and the server SHALL refuse the page or action even when it is called directly.

#### Scenario: Reviewer
- **WHEN** a reviewer of one project signs in
- **THEN** the project picker lists only that project and the activity bar shows To do, Review, Reporting and Account

#### Scenario: Direct address
- **WHEN** a reviewer opens `/admin/users`
- **THEN** the page "You have no access to this page." is shown

### Requirement: Starting a review costs money
Only a server admin or a project admin of the project SHALL start a review by hand. A reviewer SHALL only see results of
scheduled and webhook reviews.

#### Scenario: Reviewer asks to start
- **WHEN** the rights are asked whether a reviewer may start a review of their project
- **THEN** the answer is no

### Requirement: Users and members
Server admins SHALL add users with a one-time password shown once, assign them to any project as project admin or
reviewer, make them server admin, lock, unlock and reset them. Project admins SHALL add people to their own project; a
new user name creates the account. A project admin SHALL not see other projects or the server admin option.

#### Scenario: Project admin adds a reviewer
- **WHEN** a project admin adds a new user name as "Reviewer" on "Members"
- **THEN** the account exists with a one-time password, shown once, and belongs only to that project

### Requirement: Projects
Server admins SHALL create and delete projects. Project admins SHALL edit their project's Azure DevOps URL, technical
user, access token, rules repository and branch, code repositories, model endpoint and API key. Tokens and keys SHALL be
stored encrypted and never shown again. "Test connection" SHALL check the repositories with the project's token and list
the models with the project's key.

#### Scenario: Secrets stay hidden
- **WHEN** a project with a token and a key is saved and opened again
- **THEN** both fields say "stored" and the database holds neither in plain text

### Requirement: Look
Every page SHALL follow the Night Ops guideline with the colours of `docs/design/tokens.json`: activity bar To do, Review,
Train, Reporting, Admin and Account, header with project, search and user with role, status bar.

#### Scenario: Colours from the tokens
- **WHEN** `WebDesignTests` runs
- **THEN** every colour of the web style sheet is a token of `tokens.json`

### Requirement: End-to-end tests in every pull request
CI SHALL build the image, start it with Docker Compose and run the end-to-end tests in a browser in every pull request.

#### Scenario: Pull request
- **WHEN** a pull request is opened
- **THEN** the check "Web end-to-end (Linux)" runs first start, users, projects, roles and restart against the container
