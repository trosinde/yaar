# web-client Specification

## Purpose

YADE Web: the web client for several projects in one container, with accounts, roles, reviews, gym and webhook (decisions 81 to 84). Introduced by `add-web-client`.

## Requirements

### Requirement: Container
YADE Web SHALL run as one Docker container started with Docker Compose. All data SHALL live in the volume mounted at
`/data`. `/health` SHALL answer without sign-in and without content.

#### Scenario: Start and restart
- **WHEN** the operator runs `docker compose up -d` and later restarts the container
- **THEN** `/health` answers `ok` and users, projects and the certificate are still there

### Requirement: HTTPS with its own certificate
At the first start YADE Web SHALL create a key and a self-signed certificate in `/data/tls` and serve HTTPS with it. A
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
`yade-web reset-admin <user>` SHALL print a one-time password for a server admin.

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

### Requirement: Reviews in the browser
YADE Web SHALL show the open pull requests of a project's code repositories with the findings of their last review by
severity and how many are decided, and SHALL let every member of the project go through the findings with "Post",
"Wrong (false positive)" with a reason, and "Skip".

#### Scenario: Post a finding
- **WHEN** a member clicks "Post" on a finding
- **THEN** the finding is posted as comment in the pull request and shows "posted by <user>"

#### Scenario: Wrong without a reason
- **WHEN** a member clicks "Wrong (false positive)" without a reason
- **THEN** the page says "Say why the finding is wrong; without a reason it is not stored."

### Requirement: Only admins start a review by hand
"Review selected" SHALL be shown only to server admins and project admins of the project. The server SHALL refuse a
start by anybody else with "Only admins of this project start a review by hand.".

#### Scenario: Reviewer
- **WHEN** a reviewer opens "Open pull requests"
- **THEN** there is no "Review selected" and no checkbox, and the page says "Reviews start by schedule or webhook; you go through their findings. Admins of the project start one by hand."

### Requirement: Reviews run in the container
Reviews SHALL run in a queue of the server, one after the other, independent of the browser. "Jobs" SHALL show each
review with who or what started it, its state and its step.

#### Scenario: Browser closed
- **WHEN** an admin starts a review and closes the browser
- **THEN** the review finishes and its findings are there at the next visit

### Requirement: Scheduled reviews
A project SHALL have "Review new pull requests and new commits automatically", off by default, with an interval in
minutes. A pull request whose current commit has a saved review SHALL not be reviewed again.

#### Scenario: Unchanged pull request
- **WHEN** the schedule runs and pull request 42 has a saved review of its current commit
- **THEN** no review of pull request 42 is queued

### Requirement: Training in the browser
Project admins and server admins SHALL see the rules of a project with their next step, SHALL measure a rule in the gym
as a job of the container, SHALL read the stored result and SHALL release a rule as observe or released when the gym
proposes it.

#### Scenario: Measure and release
- **WHEN** a project admin clicks "Measure" on a draft rule with test cases and later "Release as observe" on its gym page
- **THEN** the job ends "done", the result table is shown and the release is a commit in the local rule folder

### Requirement: Nothing reaches the rule repository without a click
Releases and pull request cases SHALL stay in the local rule folder until an admin clicks "Commit and push". The page
SHALL show how many commits wait and which files changed.

#### Scenario: Push
- **WHEN** an admin clicks "Commit and push"
- **THEN** the changes are committed, the branch is pushed and the page shows "0 commit(s) to push"

### Requirement: Reviewers do not train
Reviewers SHALL have no Train and the server SHALL refuse its pages with "You have no access to this page.".

#### Scenario: Reviewer opens Train
- **WHEN** a reviewer opens `/train`
- **THEN** the page says "You have no access to this page."

### Requirement: Webhook per project
Each project SHALL have the address `/hooks/<project>` for the Azure DevOps service hook, a secret shown once and
"Webhook active". A call with the project's secret about a pull request created or updated SHALL queue a review when the
pull request's current commit has none. A wrong secret SHALL be answered with 401, an unknown or inactive project with
404.

#### Scenario: Unchanged pull request
- **WHEN** the webhook is called for pull request 42 whose current commit was reviewed
- **THEN** the answer says "unchanged" and no review is queued

### Requirement: Certificate signed by IT
Server admins SHALL download a signing request made with the key of the server and SHALL import the signed certificate
with its chain. YADE SHALL refuse a certificate of another key with "The certificate does not belong to the key of this
server. Send the signing request of this server to IT." and SHALL use an accepted one without a restart.

#### Scenario: Import
- **WHEN** a server admin imports the certificate IT signed for the signing request of this server
- **THEN** the page says "The signed certificate is in use." and HTTPS presents it at once and after a restart

### Requirement: Usage statistics every day
YADE Web SHALL collect the usage of the reviews of each project once a day into the branch `yade-stats` of its rule
repository.

#### Scenario: Daily run
- **WHEN** a day has passed since the last collection of a project with saved reviews
- **THEN** the usage records are pushed to `yade-stats`

### Requirement: Screenshots of the web pages
The pictures of the pages that only YADE Web has SHALL be rendered by the workflow "Screenshots" from the running YADE
Web with synthetic data only, and SHALL be shown in chapter 16 of the manual. Nobody SHALL make them by hand.

#### Scenario: Change of YADE Web merged
- **WHEN** a change of `src/Yade.Web` is merged into `main`
- **THEN** the workflow renders `web-*.png` again and brings changed pictures to `main` through its pull request

### Requirement: Projects without an API key
YADE Web SHALL accept a project without endpoint or API key. For such a project it SHALL show no action that starts a review or a
measurement, and SHALL say "No model access: reviews and training are off." Project and server admins SHALL get a link to the
project settings, others the text "Ask a project admin." Findings and reports SHALL stay usable.

#### Scenario: Admin opens Train
- **WHEN** a project admin opens Train of a project without an API key
- **THEN** the rules are listed without "Measure", with the link to the project settings

#### Scenario: Form sent by hand
- **WHEN** the form "measure" or "Review selected" is sent for a project without an API key
- **THEN** the server refuses it and queues no job

#### Scenario: Webhook
- **WHEN** Azure DevOps calls the webhook of a project without an API key with the right secret
- **THEN** the answer is a success that names the missing model access and no review is queued

#### Scenario: Other project
- **WHEN** one project has no API key and another one has
- **THEN** only the first one loses the actions
