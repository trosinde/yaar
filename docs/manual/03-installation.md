# Installation and first start

## 1. Install OpenCode (optional, recommended)

Rules are written and improved with an AI assistant. YADE works with **OpenCode Desktop**; the YADE setup does **not**
install it, because OpenCode is a program of its own with its own updates and licence:

1. Open <https://opencode.ai/download> and download OpenCode Desktop for Windows.
2. Run its installer and start OpenCode once, so it can sign you in.

Without OpenCode everything except "Add cases" and "Improve in OpenCode" works. If you install it later, the manager
finds it by itself (Settings › Assistant).

## 2. Run the setup

Download `Yade-win-Setup.exe` from the [newest release](https://github.com/trosinde/yade/releases/latest) and start it
with a double-click. No admin rights are needed; no admin prompt appears. The setup:

- installs the YADE Manager, the command line `yade` and the skills for your AI assistant into `%LOCALAPPDATA%\Yade`,
- adds the manager to "Start with Windows" (switch it off in the tray menu),
- starts the manager.

Windows shows "Windows protected your PC"? SmartScreen does not know a new program yet: click "More info" and "Run
anyway". If a company policy blocks it, ask your IT to allow `Yade-win-Setup.exe` from the release page.

## 3. The setup assistant

On the first start the manager opens its **setup assistant**. It has four steps; "Back" and "Next" move between them.

![Step 1 of the setup assistant: Model source with the choices GitHub Copilot, API key and model endpoint, and Both](images/setup.png)

1. **Model source** – where the language models come from:
   - **GitHub Copilot** – your own license; YADE signs you in with a code in the browser. Nothing else to configure.
   - **API key and model endpoint** – the key and the address your team gives you.
   - **Both** – the endpoint first, GitHub Copilot only when an endpoint call fails.

   Not sure? Take GitHub Copilot if you have a license.
2. **API key and endpoint** – only with an endpoint. Paste the key (it is stored encrypted and never shown again) and
   the address of the endpoint; the host is enough, for example `https://llm.example.local`.
3. **Model check** – lists your models and sends each endpoint model a tiny test question; each line says OK or why
   not ([Updates, log and troubleshooting](12-troubleshooting.md) explains the messages). With GitHub Copilot and
   nobody signed in, **Sign in to GitHub Copilot** shows a code; enter it on the page that opens in the browser.
4. **First project** – the code repository and its target branch, the rule repository and its branch (or a local
   folder). **Check** next to each field reads the branches and the open pull requests, so you see at once whether
   the address and your access are right. **Save** stores the project. Details: [Projects](05-projects.md).

After "Save" the assistant offers the **gym models** of the project: **List models** shows your models cheapest first;
tick two or three of different price and **Save gym models** (written into `yade.json` of the rule folder, not committed
– push it later on the Rules page). It also shows whether it found OpenCode and the YADE skills. When OpenCode is missing,
**Download OpenCode Desktop** opens <https://opencode.ai/download>; YADE downloads nothing itself. "Done" opens the
page "To do".

You can open the assistant again at any time: the gear at the bottom left, then **Setup assistant**.

## 4. Check that it works

Open **Rules** in the navigation. You should see the rules of your rule repository with one next step each
([chapter 6](06-rules.md)). Then **To do** › **Run review now** › **Start** checks the open pull requests
([chapter 8](08-review.md)) – nothing is posted.

## Try it with the demo rules

The release zip `yade-<version>-win-x64.zip` contains a synthetic rule repository in the folder `demo`. To try every
step without touching real rules, unpack it, copy the folder `demo` to `C:\yade-try\rules`, and in the setup assistant
(or Settings › Projects › **Add project**) choose a local rule folder and give `C:\yade-try\rules`. The rules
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
