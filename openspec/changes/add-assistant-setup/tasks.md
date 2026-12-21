# Tasks: add-assistant-setup

## 1. Application layer
- [ ] 1.1 Find where each tool reads skills or instructions (OpenCode, Claude Code, Copilot CLI, VS Code); record it in the design. Verify: the design names each path with its documentation link.
- [ ] 1.2 `AssistantService`: status and version per tool and side, set up and remove only `yaar-*`, backup before writing. Verify: unit tests on a temporary profile folder.
- [ ] 1.3 Setup prompts and test question per side, without secrets. Verify: unit test that no prompt holds a key, URL or project name.

## 2. Manager
- [ ] 2.1 Page "AI assistants" (Settings, link from Train), drawn first on the Fat Client canvas. Verify: ViewModel tests, `DesignGuidelineTests`, the page listed in the UI guideline.
- [ ] 2.2 The update brings new skills to every tool where they were set up. Verify: test of the update step.

## 3. Docs
- [ ] 3.1 Manual chapter "AI assistants" with screenshot; YAAR Web manual: rule development from text happens in an assistant. Verify: `build/check-docs.py`.
