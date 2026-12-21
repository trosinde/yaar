## ADDED Requirements

### Requirement: Review results API with a results key
YAAR Web SHALL offer upload, list and download of a project's review results to a results key of that project. The key
SHALL be created by a project admin, shown once, stored protected, and SHALL allow nothing else.

#### Scenario: Wrong key
- **WHEN** a request carries no key or a wrong one
- **THEN** the server answers 401 and writes nothing

#### Scenario: Key of another project
- **WHEN** a request for project A carries the key of project B
- **THEN** the server answers 404

#### Scenario: Replaced key
- **WHEN** the project admin creates a new results key
- **THEN** the old key is refused from then on

### Requirement: Encrypted connection with a known certificate
The manager SHALL talk to the server only over HTTPS with the key in the header. It SHALL accept a certificate Windows
trusts, or a certificate whose fingerprint the person confirmed; another certificate SHALL stop the sync until the person
confirms its fingerprint.

#### Scenario: Self-signed certificate
- **WHEN** the person tests the connection to a server with a self-signed certificate
- **THEN** the manager shows its fingerprint, and only after the confirmation it syncs

#### Scenario: Certificate replaced
- **WHEN** the server shows another certificate than the confirmed one
- **THEN** nothing is sent, and the page asks to confirm the new fingerprint

#### Scenario: Plain HTTP
- **WHEN** the address starts with http://
- **THEN** the manager refuses it

### Requirement: Manager pushes its reviews
With a YAAR server set for the project, every sync SHALL send the own reviews the server does not have; reviews it could
not send SHALL stay "waiting" until the next sync. It SHALL NOT send imported reviews back.

#### Scenario: Server not reachable
- **WHEN** a sync runs while the server cannot be reached
- **THEN** the reviews stay "waiting", "Last sync" says why it failed, and they go with the next sync

### Requirement: Manager pulls reviews of others
On opening and refreshing the open pull requests and before a scheduled run decides what to review, the manager SHALL take
new and newer reviews from the server with the rules of the import. Pulled reviews SHALL cost nothing here.

#### Scenario: Colleague reviewed already
- **WHEN** the server has a review of the current commit of an open pull request and this computer has none
- **THEN** the manager takes it, shows its findings, and the scheduled run does not review that pull request

### Requirement: Sync state is visible and can be pushed by hand
The manager SHALL show per reviewed pull request whether its review is shared, waiting, from a colleague or only here,
SHALL offer "Share now" for a single review, and a button "Sync" that sends what waits and fetches what is new, as a
visible job, with the time and result of the last sync next to it.

#### Scenario: Sync by hand
- **WHEN** the person clicks "Sync" on Open pull requests
- **THEN** a job sends the waiting reviews and fetches new ones with progress, and "Last sync" shows the time and what it did

#### Scenario: Waiting review
- **WHEN** a review could not be sent
- **THEN** its row shows "waiting" with the reason, and "Share now" sends it and shows the server's answer

#### Scenario: Review from before the setup
- **WHEN** a review was made before the server was set
- **THEN** its row shows "waiting" and the next sync or "Share now" sends it

### Requirement: The youngest review on the server counts
For a pull request the server SHALL keep as latest the review of the newest source commit, and for the same source
commit the review saved last; the others SHALL go into the history.

#### Scenario: Same commit reviewed twice
- **WHEN** two managers upload a review of the same commit one after the other
- **THEN** the server keeps the second as latest and the first in the history, and decisions on its findings still match

### Requirement: Posting stays under the own name
Findings of pulled reviews SHALL be posted from the manager with the person's own Azure DevOps sign-in; the server SHALL
NOT post them, and decisions SHALL be shared through `yaar-stats` as before.

#### Scenario: Post a pulled finding
- **WHEN** a person posts a finding of a review a colleague made
- **THEN** the comment in the pull request carries the person's name and the decision on `yaar-stats` names the person

### Requirement: One check box for the keys in the settings export
The settings export SHALL offer one check box "Include keys" for the API key and the results keys together; without it no
key SHALL travel.

#### Scenario: Without keys
- **WHEN** "Include keys" is not ticked
- **THEN** the file has the server address and project name, but no API key and no results key, and needs no password
