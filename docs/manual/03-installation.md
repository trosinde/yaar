# Installation and first start

## 1. Install OpenCode (optional, recommended)

Rules are written and improved with an AI assistant. YADE works with **OpenCode Desktop**; the YADE setup does **not**
install it, because OpenCode is a program of its own with its own updates and licence:

1. Open <https://opencode.ai/download> and download OpenCode Desktop for Windows.
2. Run its installer and start OpenCode once, so it can sign you in.

Without OpenCode everything except "Add cases" and "Improve in OpenCode" works. If you install it later, the manager
finds it by itself (Settings › OpenCode).

## 2. Run the setup

Download `Yade-win-Setup.exe` from the [newest release](https://github.com/trosinde/yade/releases/latest) and start it
with a double-click. No admin rights are needed; no admin prompt appears. The setup:

- installs the YADE Manager, the command line `yade` and the skills for your AI assistant into `%LOCALAPPDATA%\Yade`,
- adds the manager to "Start with Windows" (switch it off in the tray menu),
- starts the manager.

Windows shows "Windows protected your PC"? SmartScreen does not know a new program yet: click "More info" and "Run
anyway". If a company policy blocks it, ask your IT to allow `Yade-win-Setup.exe` from the release page.

## 3. The setup assistant

On the first start the manager opens its **setup assistant**. It has five steps; "Next" saves a step
and opens the next one, "Back" goes back. The row at the top shows all steps with ✓ (done) or ! (something missing); click one
to open it.

![Step 1 of the setup assistant: Model source with the choices GitHub Copilot, API key and model endpoint, and Both](images/setup.png)

1. **Model source** – where the language models come from:
   - **GitHub Copilot** – your own license; YADE signs you in with a code in the browser. Nothing else to configure.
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
   **default model**. "Next" writes them into `yade.json` of the rule folder and commits it; push it later on the Rules page.
5. **OpenCode** – whether OpenCode and the YADE skills are found. When OpenCode is missing,
   **Download OpenCode Desktop** opens <https://opencode.ai/download>; YADE downloads nothing itself. **Open OpenCode** tries it at once. "Done" opens the
   page "To do".

Every step is also a section of the settings with the same name and the same form; **More in Settings › …** at the bottom opens
it. There you find what the assistant does not ask for, for example prices or the wiki. What you typed stays.

### OpenCode does not open

The step "OpenCode" of the setup assistant and Settings › OpenCode have the same form:

| Field | Use |
|---|---|
| **Open with** | "Automatic" takes your path when you entered one, else OpenCode Desktop, else `opencode` on the PATH. When OpenCode Desktop only comes to the front and shows no new session, choose "OpenCode Desktop, only the folder (older versions)" |
| **Open OpenCode** | opens it with a harmless prompt that lists the YADE skills, or says why it did not open |
| **Path** | `opencode.exe` or `OpenCode.exe`, when the search finds nothing or you want another program |
| **Environment variables** | settings of OpenCode that only exist as a variable, for example `HTTPS_PROXY`. They are set for your Windows user, so OpenCode Desktop gets them too. Close OpenCode completely and open it again afterwards. Passwords and keys are refused, because Windows stores variables unencrypted |

You can open the assistant again at any time: the gear at the bottom left, then **Setup assistant**.

### You have YADE on another computer already

Take its settings along instead of typing them again. On the old computer: Settings › **Export and import** › **Export
settings…**. On the new one: **Import settings from a file…** on the first step of the assistant.

1. **Export** – tick **Include API key** if the key should come along, give a password (at least 12 characters) or let
   **Generate password** make one, and save the file. YADE cannot recover the password.
2. Bring the file and the password to the other computer, best on two different ways.
3. **Import** – choose the file, type the password and look at the list: what is new is ticked, what differs from this
   computer is not. Nothing is written before you click **Import**, and nothing is removed.
4. Do what the list at the end says, for example sign in to GitHub Copilot. Your rule repositories are cloned again; for a
   project with a local rule folder choose the folder in the list.

In the file are projects, model source, prices, automation, review filters, reviewer groups and posting per author. Never in
the file: the GitHub Copilot sign-in, access tokens, reviews, measurements and folders of the old computer. Automatic runs
arrive switched off, and "Allow" for posting becomes "Ask", so that not two computers review the same pull requests.

**How long is the file valid?** 24 hours. After that YADE does not import it and deletes it when somebody tries. Without the
API key you can tick **No expiry (backup)**. Mind the limits: YADE deletes only the file you chose, no copies in mails or
cloud folders, and somebody who has both the file and the password can read it with other programs even later. If a file with
the API key and its password fell into the wrong hands, have the key replaced.

## 4. Check that it works

Open **Train** › **Rules**. You should see the rules of your rule repository with one next step each
([chapter 6](06-rules.md)). Then **To do** › **Run review now** › **Start** checks the open pull requests
([chapter 8](08-review.md)) – nothing is posted.

## Try it with the demo rules

The release zip `yade-<version>-win-x64.zip` contains a synthetic rule repository in the folder `demo`. To try every
step without touching real rules, unpack it, copy the folder `demo` to `C:\yade-try\rules`, and in the setup assistant
(or Settings › Project › **Add project**) choose a local rule folder and give `C:\yade-try\rules`. The rules
`DEMO-001` to `DEMO-005` then appear on the page Rules.

## Updates

The manager looks for a new version at start and every six hours. When there is one, the tray shows a notification and
the bottom left of the window says so; it installs only after you confirm ("Update now? The manager restarts."). While
a job of the manager or a `yade` command is still running, it offers to wait until they are done. An update brings the
manager, `yade` and the skills together; restart OpenCode afterwards. Settings › About and updates shows the version,
checks by hand and lets you take prereleases.

## Uninstall

First switch off the scheduled run (Settings › Automation and posting), so its tasks leave the Windows task scheduler.
Then remove "YADE" in Windows Settings › Apps. This removes the program, `yade` from the PATH, the autostart entry and
the YADE skills. Your data folder `%LOCALAPPDATA%\yade` stays (projects, model settings, rule
folders, saved reviews); delete it yourself if you want to remove them too. OpenCode stays installed.

## Without the manager

For build pipelines and for people who work only in a terminal there is the zip with `yade.exe` alone. It uses the same
data folder as the manager, so you can switch at any time. See
[The command line and your AI assistant](13-command-line.md#install-with-the-zip).
