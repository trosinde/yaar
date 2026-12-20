# Design: add-release

## D1 Skill folder

OpenCode reads personal skills from `~/.config/opencode/skills`, `~/.claude/skills` and `~/.agents/skills`; Copilot CLI
from `~/.copilot/skills` and `~/.agents/skills` (vendor docs, checked 2026-12-17). `yaar setup` writes to
`~/.agents/skills/<skill>/SKILL.md`, one place for both. `--skills-dir` overrides it. Existing YAAR skills are
overwritten (a new release brings new skills); other skills are not touched.

## D2 Setup steps

1. Skills (D1).
2. Model settings: if the file does not exist, ask for the endpoint URL and write `baseUrl`, `apiKeyEnv`, empty
   `prices`; the key is never asked here (use `yaar models key set`).
3. First project: if no project exists, ask name, repository URL, rule folder; validated like `yaar projects add`.
4. PATH (Windows only): offer to add the folder of `yaar.exe` to the user PATH so the skills can call `yaar`.
An empty answer skips a step. `--no-path` skips step 4.

## D3 Release

`release.yml` on tags `v*.*.*`: version check, tests, `dotnet publish` single file self-contained win-x64 with
`-p:Version`, signtool with the PFX secret (regular releases must be signed; prereleases with `-` may be unsigned),
zip with `yaar.exe`, `skills/`, `docs/` (without the German concept), `demo/`, `LICENSE`, `README.md`; CycloneDX SBOM,
Grype scan (fails on high or critical), `SHA256SUMS.txt`, `gh release create` (prerelease for `-` tags).
The tag is created by the owner.
