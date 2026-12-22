# Tasks: add-list-folder

- [x] 1.1 `CommitFiles.List` and `ListFolderTool` (D1, D3, D4). Verify: `ListFolderToolTests` – order, limit of 200, missing folder, path of a file,
      root, path outside the repository, control character in a name, no fetch.
- [x] 1.2 `CaseInput` lists the files of a synthetic case and the head commit of a pull request case (D6). Verify: `ListFolderToolTests.A_synthetic_case_lists_its_own_files`,
      `Lists_the_commit_without_fetching`.
- [x] 1.3 Tool and prompt only for rules that name `list_folder`, in review, gym and the correction call (D2). Verify: `ListFolderToolTests`
      (`Prompt_of_a_rule_…`, `The_gym_offers_…`), `ReferenceContextTests.Rule_that_does_not_ask_for_it_cannot_list` for the review.
- [x] 1.4 Reference rule and case with a document of an unknown name; `case.json` gets `listable` (folder → names). Verify:
      `ReferenceContextTests`.
- [ ] 1.5 GitHub Copilot gets the second tool and still refuses every other permission. `CopilotBackend` already
      passes every read tool on, no code change. Verify: owner runs one rule with a `copilot/…` model.
- [x] 1.6 Texts: `RuleTemplates`, `RuleImproveService`, `CommentAnalysisService`, skills `yaar-new-rule`, `yaar-rule-check`, `yaar-gym-improve`. Verify:
      `RuleTemplateTests`; no text says any more that the model cannot list folders (`grep -rn "list folders" src skills docs/manual README.md`).
- [x] 1.7 Docs: `README.md` (do's and don'ts), `docs/manual/06-rules.md`, `docs/gym.md` (What the model gets), `docs/architecture.md`, concept section 3
      (Read Tools: folder listing done, search open), decision 130, roadmap row 16n. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.8 Owner measures a rule that finds its design document with `list_folder` on a real pull request. Verify: the finding or its absence is
      right, and the tokens per run are acceptable next to the measurement before.
