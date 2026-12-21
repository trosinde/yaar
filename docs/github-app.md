# The YAAR GitHub App (owner, once)

YAAR signs users in to GitHub in the browser (change `add-github-host`, decision D3). For that, YAAR is registered **once** as a
GitHub App. Every user then signs in with a code; no one creates a token by hand. Time: about five minutes.

Not checked yet against the GitHub pages of today: the exact labels of the form. If a label differs, take the field with the same meaning.

## 1. Register the app
1. On github.com: profile picture › **Settings** › **Developer settings** › **GitHub Apps** › **New GitHub App**.
2. Fill in:

| Field | Value |
|---|---|
| GitHub App name | `YAAR Reviewer` (any free name; it shows on every review) |
| Description | `Reviews pull requests against your own rules.` |
| Homepage URL | `https://github.com/trosinde/yaar` |
| Callback URL | leave empty |
| Expire user authorization tokens | **off** – YAAR keeps no client secret, so it cannot refresh tokens that expire |
| Request user authorization (OAuth) during installation | off |
| **Enable Device Flow** | **on** |
| Setup URL | leave empty |
| Webhook › Active | **off** |

3. **Permissions** › Repository permissions:

| Permission | Access | What YAAR does with it |
|---|---|---|
| Contents | Read-only | clone the code at the state of the pull request |
| Pull requests | Read and write | list pull requests, read comments, send one review |
| Metadata | Read-only | (set by GitHub) read who has write access, read branch rules |

   Account permissions: none. Subscribe to events: none.
4. **Where can this GitHub App be installed?** › **Any account**, so other accounts and organizations can install it.
5. **Create GitHub App**. No private key and no client secret are needed – do not generate them.

## 2. Hand the client id to YAAR
On the page of the new app: copy the **Client ID** (starts with `Iv`; it is not the App ID). It is public and belongs into the code:
send it in the chat, or put it into `GitHubDeviceLogin.ClientId` in `src/Yaar.Core`. Nothing else from that page goes anywhere.

## 3. Install the app where YAAR shall review
- Your own repositories: on the page of the app › **Install App** › your account › only the repositories YAAR shall see.
- An organization: an admin of it opens `https://github.com/apps/<app-name>/installations/new` and chooses the repositories. This link
  goes into the manual (chapter "Projects").

## 4. Test repository for the acceptance (tasks 1.2 and 6.1)
A private repository with synthetic code only (`demo/` is a start), the app installed on it, and two open pull requests: one that breaks a
demo rule on a changed line, one by a second account without write access.
