# Installation and setup

There are two ways to install YADE:

- **The setup `Yade-win-Setup.exe` (recommended)** – installs the YADE Manager (window and tray icon), the command
  line `yade` and the skills in one go, and updates itself. See [With the setup](#with-the-setup).
- **The zip** – only the command line, for build pipelines and for people who do not want the manager. See
  [With the zip](#with-the-zip).

Both use the same data folder `%LOCALAPPDATA%\yade` (projects, model settings, rule folders, cache). You can switch
from the zip to the setup at any time; your projects and settings stay.

## With the setup

### 1. Install OpenCode first

Rules are improved with an AI assistant. YADE works with **OpenCode Desktop**; the setup does **not** install it,
because OpenCode is a program of its own with its own updates and licence. Install it yourself:

1. Open <https://opencode.ai/download> and download OpenCode Desktop for Windows.
2. Run its installer and start OpenCode once, so it can sign you in.

Without OpenCode everything except "Improve" works: setup, gym, reviews and reports. If you install OpenCode later,
the manager finds it by itself (Settings › Assistant). OpenCode on the command line (`opencode` on the PATH) works as
well.

### 2. Run the setup

Download `Yade-win-Setup.exe` from the [newest release](https://github.com/trosinde/yade/releases/latest) and run it.
No admin rights are needed. The setup installs into `%LOCALAPPDATA%\Yade`, and then:

- puts `yade` on your PATH, so OpenCode and the terminal find it,
- copies the YADE skills to `%USERPROFILE%\.agents\skills`,
- starts the YADE Manager and adds it to "Start with Windows" (you can switch that off in the tray menu).

### 3. Set up in the manager

On the first start the manager opens its setup assistant with four steps: **Model source**, **API key and endpoint**
(skipped for GitHub Copilot only), **Model check** and **First project**. The steps are the same as in `yade setup`
below; the manager writes the same files.

After "Save" the manager shows whether it found OpenCode and the skills. When OpenCode is missing, the button
"Download OpenCode Desktop" opens <https://opencode.ai/download>; nothing is downloaded by YADE itself.

### 4. Restart OpenCode

Close OpenCode completely and start it again: it reads the PATH and the skills only when it starts. Then ask it
`show the rules of demo` (see [Check that it works](#4-check-that-it-works)).

### Updates

The manager looks for a new version at start and every six hours and asks before it installs: "YADE <new> is
available (installed: <old>). Update now? The manager restarts." While a run or a `yade` command is still working it
waits. The update brings the manager, `yade` and the skills together. Restart OpenCode afterwards.

### Uninstall

Remove "YADE" in Windows Settings › Apps. This removes the program, the PATH entry, the autostart entry and the YADE
skills. Your data folder `%LOCALAPPDATA%\yade` stays; delete it yourself if you want to remove your projects and
settings too. OpenCode stays installed.

## With the zip

### 1. Unpack

Download `yade-<version>-win-x64.zip` from the [newest release](https://github.com/trosinde/yade/releases/latest)
and unpack it into a folder of its own, for example `%LOCALAPPDATA%\Programs\yade`. No admin rights are needed. The
folder contains `yade.exe`, the skills, this manual as PDF and a demo rule repository.

### 2. Run the setup

Open a terminal (Windows Terminal or PowerShell) in that folder and run:

```text
.\yade setup
```

The setup asks five things. **Enter always keeps what is already set**, so you can run it again at any time.

**1/5 Skills** – copies the YADE skills to `%USERPROFILE%\.agents\skills`, where OpenCode and Copilot CLI find
them. Nothing to answer.

**2/5 Model source** – where the language models come from:

```text
  1  API key and model endpoint (OpenAI format)
  2  GitHub Copilot (your own license; YADE signs you in with a code in the browser)
  3  both; the endpoint first, Copilot only when an endpoint call fails
Model source, Enter keeps 1: 2
```

Not sure? Take `2` if you have a GitHub Copilot license – nothing else to configure. Take `1` if your team gave you an
API key.

**3/5 API key and endpoint** – only for `1` and `3`. Paste the key (it is stored encrypted, never shown) and the
address of the endpoint; the host is enough, for example `https://llm.example.local`.

**4/5 Model check** – with GitHub Copilot and nobody signed in yet, YADE offers to sign you in:

```text
  You are not signed in to GitHub Copilot on this computer. Sign in now with a code in the browser? [Y/n]
  Open https://github.com/login/device and enter the code ABCD-1234
  Waiting until you confirmed it in the browser ...
  Signed in to GitHub Copilot as your-github-name.
```

The browser page opens by itself. Enter the code, confirm, and come back to the terminal. This is needed once per
computer; later `yade models copilot login` does the same.

Then YADE lists the models and sends each endpoint model a tiny test question:

```text
  Model          Status  Time
  model-a        OK       1.2s
  model-b        FAIL     0.4s  401: no access to this model
  1 of 2 models available.
```

A `FAIL` line explains the reason; see [Messages and troubleshooting](10-troubleshooting.md). Copilot models are only
listed, not tested, because each call counts against your plan.

**5/5 Project and PATH** – the name of your first project, then the project dialogue (see [Projects](04-projects.md)).
Finally:

```text
Add C:\Users\me\AppData\Local\Programs\yade to your PATH so the skills can run yade? [y/N] y
PATH updated; open a new terminal.
```

Answer `y`: your assistant needs to find `yade`.

### 3. Restart your assistant

Close OpenCode or Copilot CLI completely and start it again. Programs read the PATH and the skills only when they
start.

### 4. Check that it works

In a **new** terminal:

```text
yade --version
yade 0.1.0+4a61ec5 (built 2026-12-18 07:14, C:\Users\me\AppData\Local\Programs\yade\yade.exe)
```

The path shows which `yade.exe` runs – useful after an update. Then ask your assistant:

```text
show the rules of demo
```

You should see a table of your rules. If the assistant answers with its own summary instead, it did not find `yade`:
see [Messages and troubleshooting](10-troubleshooting.md#the-assistant-does-not-run-yade).

## Try it with the demo

The zip contains a synthetic rule repository under `demo`. To try every step without touching real rules:

```text
xcopy /e /i demo C:\yade-try\rules
cd C:\yade-try\rules
git init
git add -A
git commit -m start
yade projects add
```

In the dialogue give your code repository, then press Enter at the rule repository question and enter
`C:\yade-try\rules` as local folder. [try-it.md](../try-it.md) is a guided pass through all commands with this setup.

## Update the zip installation

With the zip there are no automatic updates. Unpack the new zip over the old folder (or into a new one), then run `yade setup` again and press Enter everywhere –
it installs the new skills and keeps your settings. Restart your assistant. `yade --version` shows the new commit.
