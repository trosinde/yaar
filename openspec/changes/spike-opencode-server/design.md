# Design: spike-opencode-server

## What the documentation says

Read on 19.12.2026, **not tried**. The spike confirms or corrects each line.

| Topic | OpenCode 1 | OpenCode 2 | Source |
|---|---|---|---|
| Program | npm `opencode-ai`, `1.x` | npm `@opencode/cli`, `2.x`; Desktop brings its own copy | [1] [2] |
| Server | every program starts its own `opencode serve` | one background service per user, shared by terminal, Desktop and integrations; `opencode serve` still starts a separate one | [3] [4] |
| Port | 4096 | service 49374, on Windows 28894; `serve` 4096 or the next free one | [4] |
| Sign-in | `OPENCODE_SERVER_PASSWORD` | HTTP Basic, user always `opencode`; `OPENCODE_PASSWORD` for `serve`; the service keeps its own | [5] [3] |
| API | `/session`, `/event`, description at `/doc` | `/api/session`, `/api/event`, `/api/info`; not compatible | [5] [4] |
| Wrong version | – | old addresses can answer with a web page and status 200, so a status code proves nothing | [6] |
| Prompt | – | `POST /api/session/{id}/prompt` returns when queued; the end comes as `session.execution.succeeded`, `failed` or `interrupted` | [4] [3] |
| Link of Desktop | `open-project`, `new-session` | `new-session?directory=…&prompt=…`, with a question first; `open-project` probably gone | [7] [8] |
| Variables | – | `opencode service set env NAME value` passes variables to the service | [9] |
| Files outside the folder | asks | allowed unless a rule says `ask` | [5] |

[1] https://vibeide.dev/blog/install-opencode/ · [2] https://caprock.dev/guides/opencode-desktop-app/ ·
[3] https://kimaki.dev/blog/opencode-v2-migration · [4] https://everpod.ai/guides/opencode-server-api ·
[5] https://opencode.ai/docs/migrate-v1/ ·
[6] https://github.com/verseles/codewalk/blob/main/ai-docs-for-opencode-v2/opencode_v2_server.md ·
[7] https://github.com/anomalyco/opencode/pull/57246 · [8] https://github.com/anomalyco/opencode/pull/67170 ·
[9] https://opencode.ai/docs/cli/commands/

Only [5] and [9] are official documentation; the others are third parties or pull requests.

## D1 How YAAR depends on OpenCode

| Option | For | Against |
|---|---|---|
| **A Join the user's background service** | nothing to start twice; the session is visible in Desktop, so the user can go on there; the user's models and sign-ins apply | a service the user owns: YAAR must never stop or reconfigure it; its variables and rules apply to everything |
| **B Own `opencode serve` per manager** | own password, variables and end; nothing of the user's is touched | second server on the same data; sessions perhaps not visible in Desktop |
| C Ship OpenCode with YAAR | known version | a much larger setup; updates and security fixes become YAAR's job, against decision 48 |
| D JavaScript package of OpenCode | official client | Node.js as a new dependency next to .NET |

**Starting point: A, with B as the second choice; C and D are out.** The spike tries A and B and decides by the questions
in the report. Whatever wins, the dependency stays small:

- OpenCode is installed by the user; YAAR finds it and never installs or updates it (decision 48).
- One interface in `Yaar.Application` (start a task, events, answer, stop). Only its implementation knows OpenCode.
- A hand-written HTTP client for the few addresses needed, no generated client for the whole API.
- A minimum version, checked with `/api/info` by reading the JSON. Missing, too old or not reachable: today's way (open
  OpenCode, prompt on the clipboard) with the reason in one line.

## D2 Safety

- Loopback only. The password is read when needed, never stored, logged or printed by YAAR.
- YAAR never answers a permission question by itself and never uses `--auto`.
- The session asks before shell commands other than `yaar …` and before touching files outside the rule folder. Since
  OpenCode 2 allows the latter by default, the spike must prove that the rule for the session works.
- The spike uses a copy of `demo/` only. Its report contains no path, host, model sign-in or code of a real project.

## D3 What the spike program does

`spikes/opencode-server/` is a .NET 10 console program, not in `Yaar.slnx`, not shipped. One command per question, each prints
what it sent, what came back and how long it took: `info`, `ask`, `permission`, `stop`, `reconnect`. It is kept as an example for
`add-gym-assistant` and deleted when that change is merged.

## D4 Go or no-go

**Go** when all of these hold on the owner's computer: questions 2 to 7 answered with yes for A or for B, the skill improved the
demo rule with at least one question answered from the program, and no command ran without its question. Otherwise no-go: the
report says what is missing, and "Improve in OpenCode" stays as it is.

## D5 Configuring OpenCode

Requirement of the owner: what makes OpenCode work is set in the setup assistant **and** in the settings. `add-opencode-settings` covers
opening it: way, path, environment variables of the Windows user, and "Open OpenCode" as a try. Open is only what a server needs:

| Setting | Question |
|---|---|
| Connection: automatic (D1), or the address of a running server | 2, 9 |
| Password of a server the user runs; goes to the Windows credential store, never into a file or a variable | 3 |
| Model for the session | 10 |

They go into the same form (decision 78). Nothing is offered that the manager does not use.
