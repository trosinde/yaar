# 16. The web client

**YAAR Web** is YAAR in the browser for several projects at once. It runs as one Docker container on a server in your
company network, or on your own computer to try it. It looks and works like the YAAR Manager; this chapter covers what
is different: running the container, signing in, roles, users and projects.

You sign in, see the projects you have a role in, go through the findings of reviews, and project admins train the
rules. Everybody with a role reads the reports of the project; improving a rule with an AI assistant stays in the manager.

## Run the container

What the host needs:

- **Docker with Compose** on a Linux host (or Docker Desktop to try it on your computer).
- **A fixed host name** in the company network, for example `yaar.example.local`. The certificate is made for this
  name; if it changes, the certificate has to be made again.
- **Network**: the browsers of the users reach the host by HTTPS on the chosen port. The Azure DevOps Server lies in the
  same network and can reach the host for the webhooks. The host fetches the image from `ghcr.io` (or you bring it as a
  file, see below). The container itself reaches the Azure DevOps Server (git and REST) and the model endpoint of your
  API key. It may reach `api.github.com` for the update notice: once a day it asks for a newer release, which tells
  GitHub the address of your server. `YAAR_UPDATE_CHECK=false` in `.env` switches that off; without the connection
  nothing else changes.
- **Backup** of the Docker volume `yaar_yaar-data`, taken while YAAR Web is stopped: it holds the database (with its
  write-ahead log `yaar.db-wal`), the keys and the certificate. Without the keys the stored access tokens and API keys
  cannot be read any more.

### Start from a release

Every release brings YAAR Web: the image `ghcr.io/trosinde/yaar-web:<version>`, the Compose file
`yaar-web-<version>-compose.yml` that names exactly this image, the image as a file and its SBOM. You need no copy of
the source code.

1. Download `yaar-web-<version>-compose.yml` from the release into a folder of its own on the host.
2. Next to it, create a file `.env` with the host name and the port
   ([`deploy/web/.env.example`](../../deploy/web/.env.example) in the repository shows every setting):

   ```text
   YAAR_WEB_HOSTNAME=yaar.example.local
   YAAR_WEB_PORT=8443
   ```

   Never put a token or a key into `.env`.
3. Run `docker compose -f yaar-web-<version>-compose.yml up -d`. Docker fetches exactly the image of this release.
4. Open `https://<host name>:<port>`. The browser warns once about the certificate: at the first start YAAR made its
   own key and a self-signed certificate. On a server, let IT sign it (see "Certificate"); the key never leaves the
   container.

`docker compose -f yaar-web-<version>-compose.yml ps` shows whether the container is healthy; it answers on `/health`.
The status bar of every page shows the version, for example `YAAR web 0.1.0-rc11`.

### Without access to ghcr.io

When the host cannot reach `ghcr.io`, bring the image as a file:

1. Download `yaar-web-<version>-compose.yml`, `yaar-web-<version>-image.tar.gz` and `SHA256SUMS.txt` from the release,
   for example on a computer with internet, and copy them to the host.
2. Check the files: `sha256sum --ignore-missing -c SHA256SUMS.txt` says `OK` for both.
3. Load the image: `docker load -i yaar-web-<version>-image.tar.gz`.
4. In `.env`, add the name of the image with its version, so Docker does not ask the registry:

   ```text
   YAAR_WEB_IMAGE=ghcr.io/trosinde/yaar-web:<version>
   ```

5. Run `docker compose -f yaar-web-<version>-compose.yml up -d --pull never`.

### Update

An update keeps users, projects, keys and the certificate: they are in the volume `yaar_yaar-data`, also when YAAR Web
ran from the source code before.

When a newer release exists, server admins see **Update: <version>** in the status bar and the card **Update available**
on **Admin** › **Server**, with the release notes and these steps as commands to copy, filled with both versions. YAAR
Web never updates itself. Below the card, **Admin** › **Server** says when it last checked, "Could not check for updates –
see the releases" when GitHub did not answer, or "Update check is off". A prerelease is offered only while a prerelease
runs.

1. Download the Compose file of the new release (and, without access to `ghcr.io`, its image file; load it and set the
   new version in `YAAR_WEB_IMAGE`).
2. Stop the old one in the same folder:

   ```sh
   docker compose -f yaar-web-<old version>-compose.yml down
   ```

   Never add `-v` to `down`: it deletes the volume.
3. Back up the volume while YAAR Web is stopped. The database writes ahead into `yaar.db-wal`; a copy taken while it
   runs can miss the last changes.

   ```sh
   docker run --rm -v yaar_yaar-data:/data -v "$PWD":/backup alpine tar czf /backup/yaar-data.tar.gz -C /data .
   ```

4. Start the new one with the same `.env`:

   ```sh
   docker compose -f yaar-web-<new version>-compose.yml up -d
   ```

### Build from the source code

For developers: in a copy of the repository, copy `deploy/web/.env.example` to `deploy/web/.env`, set host name and
port, and run `docker compose up -d --build` in `deploy/web`. It uses the same volume `yaar_yaar-data` as a release.

## First start

As long as the server has no user, every address leads to **Create the first server admin**. Enter user name, display
name and a password twice (at least 12 characters with upper case, lower case and a digit) and click **Create server
admin and sign in**. Add a second server admin soon, so somebody can always get in.

![First start of YAAR Web: Create the first server admin with user name, display name and the password twice](images/web-first-start.png)

Everybody else signs in with user name and password:

![The sign-in page of YAAR Web](images/web-sign-in.png)

## Roles

| | Server admin | Project admin | Reviewer |
|---|---|---|---|
| Sees | every project | projects with a role | projects with a role |
| To do, Review, Reporting | yes | yes | yes |
| Review new pull requests for the quality report, read comment threads, collect statistics | yes | own projects | no |
| Costs and rule development | all projects, and their sum | own projects | no |
| Performance | all projects | own projects | no |
| Start a review by hand | yes | own projects | no |
| Go through findings, post comments | yes | yes | yes |
| Train: rules, gym, release | yes | own projects | no |
| Project settings: Azure DevOps, API key | all | own projects | no |
| Add people to a project | any project | own projects | no |
| Create and delete projects, all users, server | yes | no | no |

A review started by hand costs money, so reviewers never start one: they go through the findings of scheduled reviews
and of reviews started by a webhook. Developers need no account; they get the findings as comments in their pull
requests. What a role may not do is not shown at all, and the server refuses it even when the address is typed.

![A reviewer after signing in: the page To do of the project demo, with To do, Review and Reporting in the navigation and no Train and no Admin](images/web-reviewer.png)

## Projects

Server admins add a project under **Admin** › **Projects** with a short name (lower-case letters, digits, hyphens).
Its settings open next; project admins edit them later under **Admin** › **Settings**:

- **Azure DevOps** – the technical user of this project and its access token (PAT). Comments go out under this user;
  give it rights for this project only.
- **Repositories** – address of the rule repository and its branch, the code repositories one per line.
- **Model access** – the endpoint and the **API key of this project**. Each project has its own key, so costs are
  billed per project. Both are optional: without them the pages say "No model access: reviews and training are off.", the
  buttons **Review selected** and **Measure** are not shown, and schedule and webhook start nothing. Rules, findings and
  reports can be read as before.

Access token and API key are stored encrypted and never shown again; the field says "stored". Type into it only to
replace the value. **Test connection** checks every repository with the project's token and lists the models with its
key. Only server admins delete a project. That stops its jobs and removes its members, secrets, reviews, decisions and files from the
server; the rules stay in the rule repository, releases not pushed yet are lost.

![Admin › Settings of the project demo: Azure DevOps with the technical user and the stored access token, the repositories, model access with the stored API key, new pull requests and webhook](images/web-project-settings.png)

### Review results from a manager

Reviews made with the manager can come to the server, so nobody pays for them twice. Under **Admin** › **Settings**, card
**Review results**, project admins and server admins choose a file the manager exported
([chapter 3](03-installation.md#take-the-review-results-along)) and click **Import review results…**. The list shows each
pull request as **new**, **newer**, **same**, **older** or **not possible** (for example a repository that is not a code
repository of this project); new and newer are ticked. **Import chosen pull requests** writes them, **Cancel** deletes the
upload. Nothing is written while a job of the project runs, and nothing is removed.

Imported reviews show on **Review** and **Findings** at once, count in the reports and keep schedule and webhook from
reviewing the same commit again. They cost nothing on this server; Today and the costs leave them out. **Export review
results…** below gives the way back: the reviews of the project – of one code repository and reviewed since a day, if you
choose – as a file a manager imports. The file holds code quotes: give it only to people with access to the code, never
into the rule repository. Reviewers have neither import nor export.

### Shared results for the managers of a team

Managers of the team can share their reviews through the server ([chapter 3](03-installation.md#sharing-reviews-in-a-team)).
On **Admin** › **Settings**, card **Results key for managers**, a project admin clicks **New results key**; it is shown
only once – pass it on to the team – and the old one stops working at once. Below it stands the **certificate fingerprint**
(SHA-256) of this server; a manager shows the same fingerprint when the certificate is self-signed, so the person can compare
before trusting it.

With the key a manager can only list, download and upload review results of this project – no review, no decision, no
settings, no posting. Comments are posted by each manager under its user's own name; decisions go through the rule
repository as before. Uploads count like imports: the newer commit wins, for the same commit the review sent last; they cost
nothing on this server and appear on Review and Findings at once. Every upload and download is in the audit log.

The interface for programs, all with `Authorization: Bearer <results key>` and only over https:

| Call | Answer |
|---|---|
| `GET /api/projects/<name>/reviews` | one line per pull request: repository, pull request, source commit, saved |
| `GET /api/projects/<name>/reviews/<pr>?repository=<url>` | the review with its history as a `.yaar-reviews` file |
| `PUT /api/projects/<name>/reviews` | a `.yaar-reviews` file (at most 200 MB); answers per pull request new, newer, same, older or not possible |

No key or a wrong one: 401. A key of another project: 404.

## Users and members

- **Server admins**: **Admin** › **Users** lists everybody with roles, last sign-in and status. **Add user** creates an
  account with a one-time password, shown once, and gives it roles in any project and, if wanted, server admin rights.
  On a user's page they change rights, set a new one-time password, lock and unlock.
- **Project admins**: **Admin** › **Members** shows the people of their project. **Add** with a user name adds an
  existing account, or creates it with a one-time password shown once. They change roles in their project, remove
  people and set one-time passwords for people who have no rights outside their projects.

![Admin › Users: the server admin, a project admin and a reviewer with their roles, last sign-in and status](images/web-users.png)

![Add user: the account paul was created as project admin of demo; its one-time password is shown once](images/web-user-new.png)

![Admin › Members of the project demo, as its project admin: rob was added as reviewer with a one-time password](images/web-members.png)

YAAR sends no e-mail. Give the one-time password to the person yourself; at the first sign-in they have to choose
their own password before anything else opens.

![Change password at the first sign-in: current one-time password, new password twice](images/web-change-password.png)

## Review

**Review** › **Open pull requests** lists the open pull requests of every code repository of the project: the findings of
their last review by severity, how many are decided, and "new commit since" when the pull request changed after it.

- **Who starts a review.** Every review costs money, so only admins of the project start one by hand: tick the pull
  requests and click **Review selected**. YAAR first shows what it may cost – "At most 24 model calls · about 0.31 USD",
  from the project's own earlier calls, or "no cost data yet" before the first review – and starts only when you click
  **Start**; **Cancel** starts nothing. Reviewers have no button; they see the results of the scheduled reviews.
- **Today.** To do shows the admins of the project what its reviews cost today and how many model calls they made.
  Reviewers see no money.
- **Scheduled reviews.** Under **Admin** › **Settings** › **New pull requests**, a project admin switches on "Review new
  pull requests and new commits automatically" and sets how often YAAR looks. Only rules without a result
  for the current commit run: all after a new commit, otherwise new, changed and failed ones. A rule that failed three times is
  left out until it or the pull request changes; an admin can start the review by hand.
- **Jobs.** Reviews run in the container, also when you close the browser: one after the other in each project, up to three
  projects at once, so a project whose server does not answer holds up no other. What waits goes on after a restart of the
  server; a job the server was stopped in is shown as failed, start it again. **Jobs** shows who or what started each one, its
  state and its step. Admins of the project end one with **Stop**; it can be started again at once.
- **Findings.** **Last run** lists every reviewed pull request; **Findings** shows each finding with its place, the code
  and the fix. Findings with one cause are one entry with all its places ([chapter 8](08-review.md#findings-with-one-cause)); a place
  can be decided alone. While reviews from before are not grouped yet, admins of the project have **Group findings** on
  **Last run**, with the estimate first. Below each finding is one text area, **Comment on your decision – Post, Wrong or Skip**, with the buttons
  of the manager's editor – **Link** (Ctrl+K), **Bold** (Ctrl+B), **List**, **Code**, Enter in a list, an address pasted over a
  word – and a preview below it while the text has formatting; the text is not coloured while typing. Ctrl+Enter in the
  field stores the finding as wrong. **Post** writes the finding as a comment into the pull request (under the project's
  technical user), **Wrong (false positive)** needs the comment and becomes a test case for the gym, **Skip** leaves it.
  A stored comment is shown formatted with its lines; links only to `http://` and `https://`, HTML as text, no pictures.
  Without JavaScript the text areas work as plain fields. To do counts what nobody decided.
  Below the title, the bar of the pull request says how many rules of the review found something, failed, found nothing
  or had no matching file; **Show** lists them.
  Decisions are shared with the managers of the team, in both directions and within about a minute, through the rule repository
  ([Review](08-review.md)); `"triage": { "shared": false }` in `yaar.json` keeps them on the server. The technical user needs the right
  to push the branch `yaar-stats`. Without it the decisions count on the server, and **Findings** says why they are not shared.
  **Change decision** under a decided finding gives it a new one, as in the manager ([Review](08-review.md#changing-a-decision)):
  changing the decision of someone else needs a comment; posted → wrong or skip answers the comment "Withdrawn: <your
  comment>" and closes its thread – the field says so before you type; wrong → post or skip takes the test case back, which leaves the rule repository with the next
  **Commit and push**. The decision is replaced; the audit log keeps the old one.
  A comment that is on the pull request already, from the manager or the pipeline, shows the finding as posted and is never
  posted a second time. If someone decided a finding after you opened the page, YAAR tells you and changes nothing. A decision
  stays with its finding when the pull request is reviewed again.
- **Report a missed problem …** in the bar of the pull request, also for a review that found nothing: a problem that a rule
  of this review did not find – the rule, the file as a path in the repository, if you know it the line, and what the rule
  missed (needed) – becomes a bad test case of this pull request in the rule folder.
  Everybody who decides on findings can do it; **Commit and push** under Train sends it, and the next measurement shows
  whether the rule finds it.

## Train

**Train** is for project admins and server admins; reviewers do not see it. The role in the chosen project counts: an admin of one
project who is a reviewer in another has no Train there.

- **Rules** lists the rules of the project with status, level, model, quality and the next step. **Measure** shows the most model
  calls and the estimate in USD of the measurement, and **Start** runs the gym for the rule as a job (see **Jobs**);
  **Results** opens its gym page. **Measure untested** measures every rule whose next step is "measure" or that was measured
  with an older prompt of YAAR: it asks first with the rules, the most model calls and the estimate, then **Start** queues one
  measurement per rule. An observe rule that meets the thresholds of `yaar.json` shows "ready for released"; To do counts them.
- The **gym page** of a rule shows the stored result: models, cases, runs and cost, and for an observe rule how far it is from
  released. When the gym proposes it, **Release as observe** or **Release as released** commits the release in the project's
  rule folder.
- **Write examples** writes the section "Examples" into every rule from its synthetic bad and good case
  ([Rules](06-rules.md#examples-and-wiki)); rules without both are listed with the reason. **Write wiki pages** writes the wiki page of
  every rule. Both change only the rule folder of this server; **Commit and push** sends them.
- **Rule folder** on the page Rules says how many commits wait and which files changed – releases and the cases of
  "Wrong". Nothing reaches the rule repository until you click **Commit and push**. In Azure DevOps that opens a pull
  request into the rule branch that completes by itself; when a policy waits for a reviewer, the page names it. **Update
  rules** fetches what others published and keeps what waits on this server. The line **Rule folder** says how many commits the
  rule branch is ahead and when YAAR looked; opening the page looks again in the background when that is more than five minutes
  ago.
- When the rule branch and this server changed the same place of a rule, nothing is changed and the page names the file.
  **Take the rule branch** gives this server the rules of the branch; what it had stays in a branch of the rule folder.
  Reviews go on meanwhile with the rules this server has and say so in their result.
- **New rules** (side bar Train, admins of the project only) finds rule candidates in review comments without OpenCode,
  as in the manager ([Rules](06-rules.md#new-rules-from-review-comments)). Every step is a job in the container: **Scan
  who wrote comments** lists the people of the completed pull requests of the period (one code repository at a time),
  **Save choice** writes the ticked ones into `yaar.json` of the rule folder, **Collect comments** keeps their comments
  in the data volume (no model call). **Find candidates** shows the estimate first; **Start** reads them. In the
  candidates table, **Create drafts and measure** writes draft rules with a synthetic bad and good case and queues a
  measurement for each, **Add as cases** adds a case to the rule that covers a candidate, **Skip** notes it in
  `evaluation/discovery.md`. Drafts, cases and skips stay in the rule folder of this server until **Commit and push**.
- **Improve** on the results page of a rule asks the model for a proposal, as in the manager
  ([Gym](07-gym.md#improve-a-rule-that-does-not-pass)): estimate card, then a job; the proposal shows the step, the change
  as a diff and a synthetic case. **Accept and measure again** writes it into the rule folder of this server and shows the
  estimate of the measurement; **Reject · go to step 3** asks for a case only; **Reject** drops it. Three rounds at most.
- "Improve in OpenCode" stays in the YAAR Manager.

## Reporting

The id of a rule and the number of a pull request are links on every page. A pull request opens its findings, one without a review opens
on its host and shows **↗**. A rule opens in **Train**; reviewers, who have no Train, get its wiki page when the project has one.

**Reporting** has the reports of the manager ([Reports](10-reports.md)) for the chosen project, from the same numbers as
`yaar report`. Everybody with a role in the project reads them; reading costs nothing, because the reports count the
saved reviews only. A project with several code repositories shows one at a time (**Repository**).

- **Quality** – the quality report: period (the last 90 days unless you change it), **Rules** released or released and
  observe, **with open pull requests**, **Compare periods**, **Group by** path or team when the project has teams. The
  options are in the address, so a link shows the same report. **Download Markdown** and **Download HTML** give the report
  as a file; for a PDF print the HTML from the browser. When pull requests of the period have no review with the rules in
  scope, admins of the project see **Review N new pull requests**: YAAR shows the estimate, **Start** queues one job, and
  the report counts them when it is done. Reviewers see how many are missing.
- **Rule effectiveness** – per rule reviews, applicable, findings, decisions, precision and cost, and for observe rules
  the checklist "From observe to released". Admins of the project also have **Read comment threads** (asks Azure DevOps)
  and **Collect statistics now** (YAAR Web collects them once a day anyway).
  On an observe rule that is ready, admins of the project have **Release as released**; **Back to gym** opens its gym page
  with the estimate of a new measurement.
- **Coverage** – completed pull requests with a review of the reviewer group, per month, and those merged without one
  although YAAR found critical or major. No report shows numbers per person; "Mine" stays in the manager.
- **Costs** – for admins of the project and server admins only; reviewers see no money. The cost page of the manager
  for the project's rule repository: execution and training per month and year (all users of the rule repository), the
  months of a year, the rules of a month, calls without price, projections, and "Rule development and training budget"
  with **New rules planned for next year** and **Use in projection**. **Refresh** reads the rule repository again;
  **Download Markdown** and **Download CSV** give the overview as a file.
- **Admin** › **Costs** shows server admins every project with this month, this year and the expected year, and the sum.
  Projects that share a rule repository have the same costs; they are marked and count once in the sum.
- **Performance** – same rights as Costs. The performance page of the manager: reviews, pull requests, time and cost per
  day, week, month and year, and the rules slowest first with runs, cost per run, findings and the marks "removal
  candidate" and "expensive" (see [Reports](10-reports.md#performance)). **Refresh** reads the rule repository again.
- **Admin** › **Performance** shows server admins every project with its reviews this week and this year, run time,
  mean time, cost and marked rules, the project with the longest run time first; the name opens the project's page.

## Webhook

On the server, new pull requests are reviewed without a click when Azure DevOps calls YAAR:

1. Under **Admin** › **Settings** › **New pull requests**, click **New secret**. YAAR shows the secret once; copy it.
2. Tick **Webhook active** and **Save**.
3. In Azure DevOps: **Project settings** › **Service hooks** › **Web Hooks**, once for "Pull request created" and once
   for "Pull request updated". URL: the address shown in the settings (`https://<host name>:<port>/hooks/<project>`).
   HTTP header: `X-YAAR-Secret: <secret>` (or the secret as basic-auth password).

YAAR reads only the number and the repository of the pull request from the call, fetches the pull request itself and
reviews it when its current commit was not reviewed yet. A new secret makes the old one invalid at once.

## Certificate

**Admin** › **Certificate** (server admins) shows the certificate in use. To get one that browsers trust:

1. Check the host name and the other names, then **Download signing request (.csr)**. It is made with the key of this
   server; send the file to IT.
2. When IT sends the signed certificate and its chain, choose both files and click **Switch to this certificate**. YAAR
   checks that the certificate belongs to this server's key and is valid, and uses it at once, without a restart.

30 days before the certificate ends, the page says so: send a new signing request.

![Admin › Certificate: the certificate in use, the signing request to download and the import of the certificate IT signed](images/web-certificate.png)

## Forgotten password

Ask your project admin or a server admin for a one-time password. If the last server admin cannot sign in any more,
somebody with access to the Docker host runs:

`docker exec yaar-web yaar-web reset-admin <user name>`

It prints a one-time password for that server admin and unlocks the account. After five wrong passwords an account is
locked for 15 minutes.

## What comes next

- Sign-in with the company account (single sign-on); roles stay in YAAR.
