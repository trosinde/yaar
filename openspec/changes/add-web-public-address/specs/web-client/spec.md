## ADDED Requirements

### Requirement: Public address of the server
YAAR Web SHALL keep one public address of the form `https://<host>[:<port>]`. The names of certificates it makes, the
signing request and every link or address YAAR Web shows for use outside the browser SHALL come from it. Server admins, and
nobody else, SHALL change it on Admin › Server. `YAAR_WEB_HOSTNAME` SHALL only fill in the suggestion. Every change SHALL be
in the audit log.

#### Scenario: Address with a path
- **WHEN** a server admin enters `https://yaar.example.local/tool`
- **THEN** the page says "Enter the address as https://host:port." and the old address stays

#### Scenario: Port differs from the container
- **WHEN** the public address is `https://yaar.example.local:9443` while YAAR Web listens on 8443 in the container
- **THEN** the webhook address of the project demo is `https://yaar.example.local:9443/hooks/demo`

#### Scenario: Variable changed later
- **WHEN** the public address is set and the container restarts with another `YAAR_WEB_HOSTNAME`
- **THEN** the public address stays as it was

### Requirement: Change of the public address
When the certificate does not cover the host name of a new public address, saving SHALL lead to Admin › Certificate with the
signing request filled in for the new name. A self-signed certificate SHALL be made again for the new name with the same key
and used without a restart; a certificate signed by IT SHALL stay in use until another one is imported.

#### Scenario: Certificate signed by IT
- **WHEN** a server with a signed certificate for `yaar.example.local` gets the public address `https://review.example.local`
- **THEN** the signed certificate stays in use, the certificate page says that it does not cover `review.example.local`, and
  the signing request is filled in with `review.example.local`

#### Scenario: Self-signed certificate
- **WHEN** a server with a self-signed certificate gets a new host name
- **THEN** HTTPS presents a self-signed certificate for the new name with the same public key, without a restart

#### Scenario: Only the port
- **WHEN** only the port of the public address changes
- **THEN** the certificate stays the same and no signing request is asked for

### Requirement: What to update outside YAAR Web
After a change of the public address the page SHALL name what has to be updated outside YAAR Web: host name and port on the
host, the service hooks of the projects with an active webhook, and the address in the managers.

#### Scenario: Project with a webhook
- **WHEN** the public address changes and only the project demo has an active webhook
- **THEN** the page names the project demo with its new webhook address

### Requirement: Public address not set
A server without a public address SHALL work as before with the address of the browser, and SHALL show server admins "Public
address is not set." on Admin › Server with a suggestion to save.

#### Scenario: Update of a running server
- **WHEN** a server from before this change starts with the new version
- **THEN** users, projects and the certificate are unchanged and a server admin sees "Public address is not set."

## MODIFIED Requirements

### Requirement: HTTPS with its own certificate
At the first start YAAR Web SHALL create a key and a self-signed certificate in `/data/tls` and serve HTTPS with it. A
later start SHALL reuse them. Only a new host name of the public address SHALL make a self-signed certificate again, with the
same key.

#### Scenario: Same certificate after a restart
- **WHEN** the container restarts
- **THEN** the browser sees the same certificate fingerprint as before

### Requirement: First start
While no user exists, every page SHALL lead to "Create the first server admin". The account created there SHALL be a
server admin. The page SHALL also ask for the public address, filled in with a suggestion, and save both together. Once a
user exists the page SHALL not be reachable.

#### Scenario: First server admin
- **WHEN** the first person fills in user name and password twice, keeps the suggested public address and clicks "Create
  server admin and sign in"
- **THEN** they are signed in, see the activity bar with "Admin" and the public address is stored

#### Scenario: Wrong address
- **WHEN** the public address is not valid
- **THEN** no account is created and the page says "Enter the address as https://host:port."

#### Scenario: Second visit
- **WHEN** someone opens `/setup` after the first user exists
- **THEN** the page is not found

### Requirement: Certificate signed by IT
Server admins SHALL download a signing request made with the key of the server and SHALL import the signed certificate
with its chain. The signing request SHALL be filled in with the host name of the public address. YAAR SHALL refuse a
certificate of another key with "The certificate does not belong to the key of this server. Send the signing request of this
server to IT." and SHALL use an accepted one without a restart. The page SHALL say when the certificate in use does not cover
the public address.

#### Scenario: Import
- **WHEN** a server admin imports the certificate IT signed for the signing request of this server
- **THEN** the page says "The signed certificate is in use." and HTTPS presents it at once and after a restart

#### Scenario: Certificate for another name
- **WHEN** the imported certificate belongs to the key but does not cover the host name of the public address
- **THEN** it is used and the page warns that browsers will not accept it at the public address
