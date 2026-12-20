## ADDED Requirements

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
