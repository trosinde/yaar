# Installation and first start

## 1. Install OpenCode (optional, recommended)

Rules are written and improved with an AI assistant. YAAR works with **OpenCode Desktop**; the YAAR setup does **not**
install it, because OpenCode is a program of its own with its own updates and licence:

1. Open <https://opencode.ai/download> and download OpenCode Desktop for Windows.
2. Run its installer and start OpenCode once, so it can sign you in.

Without OpenCode everything except "Add cases in OpenCode" and "Improve in OpenCode" works. If you install it later, the manager
finds it by itself (Settings › OpenCode).

## 2. Run the setup

Download `YaarManager-win-Setup.exe` from the [newest release](https://github.com/trosinde/yaar/releases/latest) and start it
with a double-click. No admin rights are needed; no admin prompt appears. The setup:

- installs the YAAR Manager, the command line `yaar` and the skills for your AI assistant into `%LOCALAPPDATA%\YaarManager`,
- adds the manager to "Start with Windows" (switch it off in the tray menu),
- starts the manager.

Windows shows "Windows protected your PC"? SmartScreen does not know a new program yet: click "More info" and "Run
anyway". If a company policy blocks it, ask your IT to allow `YaarManager-win-Setup.exe` from the release page.

## 3. The setup assistant

On the first start the manager opens its **setup assistant**. It has six steps, the last one optional; "Next" saves a step
and opens the next one, "Back" goes back. The row at the top shows all steps with ✓ (done) or ! (something missing); click one
to open it.

![Step 1 of the setup assistant: Model source with the choices GitHub Copilot, API key and model endpoint, and Both](images/setup.png)

1. **Model source** – where the language models come from:
   - **GitHub Copilot** – your own license; YAAR signs you in with a code in the browser. Nothing else to configure.
   - **API key and model endpoint** – the key and the address your team gives you.
   - **Both** – the endpoint first, GitHub Copilot only when an endpoint call fails.
   - **None for now** – no key and no sign-in. You read rules, stored results and reports; the buttons for training and for
     starting reviews are not shown ([Without model access](11-models.md#without-model-access)).

   Not sure? Take GitHub Copilot if you have a license.
   With an endpoint, the fields for its address and the key appear below: the host is enough, for example
   `https://llm.example.local`; the key is stored encrypted and never shown again.
2. **Models** – **Check models** lists your models and sends each endpoint model a tiny test question; each line says OK or
   why not ([Updates, log and troubleshooting](12-troubleshooting.md) explains the messages). With GitHub Copilot and
   nobody signed in, **Sign in to GitHub Copilot** shows a code; enter it on the page that opens in the browser.
3. **Project** – the code repository and its target branch, the rule repository and its branch (or a local
   folder). **Check** next to a field reads the branches and the open pull requests, so you see at once whether
   the address and your access are right. "Next" checks everything again and stores the project. Details:
   [Projects](05-projects.md).
4. **Gym models** – the models the gym compares, cheapest first; tick two or three of different price and choose the
   **default model**. "Next" writes them into `yaar.json` of the rule folder and commits it; push it later on the Rules page.
5. **OpenCode** – whether OpenCode and the YAAR skills are found. When OpenCode is missing,
   **Download OpenCode Desktop** opens <https://opencode.ai/download>; YAAR downloads nothing itself. **Open OpenCode** tries it at once.
6. **Shared results** – optional, for teams: the address of YAAR Web, the name of the project there and the **results key**
   the project admin gave you. Then reviews are shared, so nobody reviews the same pull request twice
   ([Sharing reviews in a team](#sharing-reviews-in-a-team)). Working alone? Leave it empty. "Done" opens the page "To do".

Every step is also a section of the settings with the same name and the same form; **More in Settings › …** at the bottom opens
it. There you find what the assistant does not ask for, for example prices or the wiki. What you typed stays.

### OpenCode does not open

The step "OpenCode" of the setup assistant and Settings › OpenCode have the same form:

| Field | Use |
|---|---|
| **Open with** | "Automatic" takes your path when you entered one, else OpenCode Desktop, else `opencode` on the PATH. When OpenCode Desktop only comes to the front and shows no new session, choose "OpenCode Desktop, only the folder (older versions)" |
| **Open OpenCode** | opens it with a harmless prompt that lists the YAAR skills, or says why it did not open |
| **Path** | `opencode.exe` or `OpenCode.exe`, when the search finds nothing or you want another program |
| **Environment variables** | settings of OpenCode that only exist as a variable, for example `HTTPS_PROXY`. They are set for your Windows user, so OpenCode Desktop gets them too. Close OpenCode completely and open it again afterwards. Passwords and keys are refused, because Windows stores variables unencrypted |

You can open the assistant again at any time: the gear at the bottom left, then **Setup assistant**.

### You have YAAR on another computer already

Take its settings along instead of typing them again. On the old computer: Settings › **Export and import** › **Export
settings…**. On the new one: **Import settings from a file…** on the first step of the assistant.

1. **Export** – save the file. If the keys should come along – the API key and the results keys of
   [shared results](#sharing-reviews-in-a-team) – tick **Include keys** first: only then YAAR asks for a
   password (at least 12 characters, or let **Generate password** make one). YAAR cannot recover the password.
2. Bring the file to the other computer, and the password, if there is one, on a different way.
3. **Import** – choose the file, type the password if it has one, and look at the list: what is new is ticked, what differs from this
   computer is not. Nothing is written before you click **Import**, and nothing is removed.
4. Do what the list at the end says, for example sign in to GitHub Copilot. Your rule repositories are cloned again; for a
   project with a local rule folder choose the folder in the list.

In the file are projects, model source, prices, automation, review filters, reviewer groups, posting per author and the YAAR
servers of the projects (address, project name, confirmed certificate). Never in
the file: the GitHub Copilot sign-in, access tokens, reviews, measurements and folders of the old computer. Automatic runs
arrive switched off, and "Allow" for posting becomes "Ask", so that not two computers review the same pull requests.

**Password and validity** depend on the keys:

| | Password | Valid |
|---|---|---|
| without keys | none | always – good as a backup |
| with keys (API key, results keys) | required | 24 hours; after that YAAR does not import it and deletes it when somebody tries |

A team lead can make the setup short this way: export the settings with **Include keys**, give the file and its password to
a new colleague, who imports it on the first step of the assistant – the YAAR server is then set as well.

A file **without** the API key protects nothing: everyone with YAAR can read projects, repository addresses, model source and
prices in it. A file **with** the key: YAAR deletes only the file you chose, no copies in mails or cloud folders, and somebody
who has both the file and the password can read it with other programs even later. If a file with the API key and its password
fell into the wrong hands, have the key replaced. Files exported before this rule keep the password and validity they were
written with.

### Take the review results along

Settings are one thing, the reviews another: they stay on the computer that ran them. Instead of paying for the same
reviews again, take them along – to another computer with the manager or to YAAR Web. Settings › **Export and import**,
the part **Review results** below the settings:

1. **Export review results…** – choose the project and, if you like, **Reviewed since**, and save the file
   (`*.yaar-reviews`). It holds the latest review of every pull request with the earlier ones, code quotes and finding
   texts included. Give it only to people who have access to the code, and never put it into the rule repository.
2. **Import review results…** on the other computer – choose the file and look at the list: **new** and **newer** are
   ticked; **same** (the same commit is reviewed here already) cannot be chosen; **older** only goes into the history;
   **not possible** names why, for example a repository that is no project here. Nothing is written before you click
   **Import**, and nothing is removed.

An imported review counts like your own: its findings are in Review, you decide and post them, the reports count it, and
the scheduled run does not review that commit again. It costs nothing on this computer – the cost was counted where the
review ran. The review list says "imported" and the day. A review you run yourself later replaces it. Decisions do not
travel in the file; they are shared through the rule repository anyway. In YAAR Web the same file is imported under
**Admin** › **Settings** › **Review results** ([chapter 16](16-web-client.md#review-results-from-a-manager)).

### Sharing reviews in a team

With [file export](#take-the-review-results-along) you hand reviews over by hand. In a team it goes by itself through YAAR
Web: the server keeps the review results of the project, every manager sends its own reviews there and fetches those of the
others. Training, OpenCode and rule work stay on your computer. **You post under your own name** – the server never posts
for you – and decisions are shared through the rule repository as before.

**Set it up** under setup step 6 or Settings › **Shared results** (for the current project):

1. The project admin makes a **results key** in YAAR Web under Admin › Settings, card **Results key for managers**, and
   gives it to the team. It allows only upload and download of review results of this project.
2. Type the **address of YAAR Web** (only `https://`), the **name of the project there**, and paste the key. It is kept in
   the Windows credential store.
3. **Test connection**. Has YAAR Web a certificate Windows does not know yet – at first it is self-signed – the manager
   shows its fingerprint (SHA-256). Compare it with the one on the card in YAAR Web; only when both are the same click
   **Trust this certificate**. From then on exactly this certificate is accepted. When the server gets another one later,
   for example signed by IT, the sync stops and asks again.
4. **Save**. **Stop sharing** removes the server and the key from this computer.

**In use**, on Review › Open pull requests:

- **Sync** sends your waiting reviews and fetches new ones of your colleagues; it runs as a job you can stop. Next to it
  stands when the last sync was and what it did ("Last sync 14:02 · 1 sent · 3 fetched · 0 waiting"), or why it failed.
  Opening the page runs the same job once, and the scheduled run syncs before and after it reviews – never invisibly.
- The column **Shared** shows an icon per pull request; point at it to read what it means: a **cloud** (shared, the server
  has this review), a **cloud with an arrow** (waiting: yours, not sent yet – **Share now** sends it at once and says what
  the server did), a **person** (from a colleague: fetched, costs nothing here), or a **laptop** (only here, no server set).
- Two reviews of the same pull request: the newer commit wins; for the same commit the review sent last counts on the
  server, and a computer that has that commit already keeps its own. Decisions still find their findings – they are matched
  by rule, file and line, not by number.

### You have YADE installed

YAAR was called YADE until December 2026. **Do not uninstall YADE first** – that deletes its data folder. Accept the update
YADE offers, or run the YAAR setup; at its first start YAAR takes over projects, rule folders, model settings, the stored
key, reviews, "Start with Windows" and the scheduled run. The program folder keeps its old name after an update.

What you do once by hand:

- **Rule repository** – `yade.json` keeps working. When everybody in the team has YAAR, rename it: `git mv yade.json yaar.json`,
  commit and push. Statistics and shared decisions go to the new branch `yaar-stats`, which starts with the records of
  `yade-stats`; what somebody still sends with YADE afterwards does not arrive there.
- **Environment variables and pipelines** – `YADE_…` is now `YAAR_…` (for example `YAAR_AZDO_TOKEN`), the command is `yaar`, the
  step template `yaar-pr-check.yml`. Only the name of the key variable in your model settings stays as it is.
- **Terminal and OpenCode** – open them again, so they find `yaar` and the new skills.
- **Repository cache** – is downloaded again; delete the old one in `%LOCALAPPDATA%\yade\cache`.

## 4. Check that it works

Open **Train** › **Rules**. You should see the rules of your rule repository with one next step each
([chapter 6](06-rules.md)). Then **To do** › **Run review now** › **Start** checks the open pull requests
([chapter 8](08-review.md)) – nothing is posted.

## Try it with the demo rules

The release zip `yaar-<version>-win-x64.zip` contains a synthetic rule repository in the folder `demo`. To try every
step without touching real rules, unpack it, copy the folder `demo` to `C:\yaar-try\rules`, and in the setup assistant
(or Settings › Project › **Add project**) choose a local rule folder and give `C:\yaar-try\rules`. The rules
`DEMO-001` to `DEMO-005` then appear on the page Rules.

## AI assistants

New rules from free text or architecture documents, rule discovery and improving are conversations; they happen in your AI
assistant with the YAAR skills. Settings › **AI assistants** has one card per assistant, each with its command-line and
desktop side, like "MCP clients" of the MCP servers:

| Card | Command line | Desktop | Skills folder |
|---|---|---|---|
| Claude | Claude Code | Claude Desktop | `%USERPROFILE%\.claude\skills`; Claude Desktop has none |
| GitHub Copilot | Copilot CLI | VS Code (agent mode) | `%USERPROFILE%\.copilot\skills` |
| OpenCode | OpenCode | OpenCode Desktop | `%USERPROFILE%\.agents\skills` (the setup's default) |

Each side shows whether the skills are there ("set up", "update" when older ones are there, "not set up"). **Set up**
copies them; only the folders `yaar-*` change, other skills stay. **Copy command** gives the same as a PowerShell
command, **Copy setup prompt** a prompt to paste into the assistant, which copies the skills itself and answers the test
question. **Remove** takes the YAAR skills away again. Claude Desktop has no skills folder: **Save skills as zip** writes
one zip file per skill; add each one as a skill in Claude. Then ask the test question ("Which YAAR skills do you know?")
in the assistant. OpenCode and the Copilot CLI also read the folders of the other cards, so a skill can show twice there;
it is the same text.

## Updates

The manager looks for a new version at start and every six hours. When there is one, the tray shows a notification and
the bottom left of the window says so; it installs only after you confirm ("Update now? The manager restarts."). While
a job of the manager or a `yaar` command is still running, it offers to wait until they are done. An update brings the
manager, `yaar` and the skills together, to every assistant folder that has them (Settings › AI assistants);
restart the assistants afterwards. Settings › About and updates shows the version,
checks by hand and lets you take prereleases.

## Uninstall

First switch off the scheduled run (Settings › Automation and posting), so its tasks leave the Windows task scheduler.
Then remove "YAAR" in Windows Settings › Apps. This removes the program, `yaar` from the PATH, the autostart entry and
the YAAR skills from every assistant folder. Your data folder `%LOCALAPPDATA%\yaar` stays (projects, model settings, rule
folders, saved reviews); delete it yourself if you want to remove them too. OpenCode stays installed.

## Without the manager

For build pipelines and for people who work only in a terminal there is the zip with `yaar.exe` alone. It uses the same
data folder as the manager, so you can switch at any time. See
[The command line and your AI assistant](13-command-line.md#install-with-the-zip).
