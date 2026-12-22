# Tasks: add-finding-groups

- [ ] 1.1 `Groups` in `ReviewResult` and the synthetic cases in `demo/grouping/` (D7, D14). Verify: `FindingGroupTests` – a review saved before loads; export and import keep the
      groups; `demo/README.md` names the folder.
- [ ] 1.2 Step 1 without a model, leading finding, same status only (D2, D5, D6). Verify: `FindingGroupTests` with `same-using-two-files`, `near-but-different`,
      `released-and-observe`.
- [ ] 1.3 Step 2: when to ask, prompt, check of the answer, packages (D3, D4, D12). Verify: `FindingGroupTests` with a stand-in for the model and the other
      cases; no call for one finding or for findings without anything in common; the prompt holds no diff.
- [ ] 1.4 After every review in manager, command line, YAAR Web and pipeline; again after `ReviewMerge` only when the findings changed (D7). Verify:
      `ReviewWorkflowTests`; the prompts of the rules are unchanged (`ReferenceContextTests`).
- [ ] 1.5 Decisions of a group, one comment, one place leaves the group; automatic posting (D8–D10). Verify: `FindingDecisionsTests` – post, skip, wrong with a
      second rule, change of a posted group, a colleague's decision on one place; one comment in the fake host; `AutomationTests`.
- [ ] 1.6 Finding queue of the manager and `Findings.razor`: cause, "Also at", "Also violates", place opens with code and own decision; numbers (D9, D11).
      Verify: `ReviewPagesTests`, end-to-end review stage, `DesignGuidelineTests`.
- [ ] 1.7 Setting `grouping` in `yaar.json` and in the project settings; cost as "Grouping" (D12). Verify: `RuleConfigFileTests`, `CostSumTests`; a call without a price is
      shown as such.
- [ ] 1.8 "Group findings" on Last run and `yaar review group` for reviews that exist (D13). Verify: `ReviewPagesTests`, `ReviewCommandTests` – estimate first, second run does
      nothing, decided findings stay.
- [ ] 1.9 Skills `yaar-new-rule`, `yaar-rule-check`, `yaar-gym-improve` and the rule template: a rule needs no sentence such as "one finding per cause", YAAR
      groups. Verify: `RuleTemplateTests`, reading.
- [ ] 1.10 Docs: `docs/manual/08-review.md`, `10-reports.md`, `13-command-line.md`, `15-reference.md`, `16-web-client.md`, `README.md`, `docs/architecture.md`, `docs/konzept/yaar-konzept.md`,
      roadmap row to done. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.11 Owner groups an existing review on his computer. Verify: no group joins two different problems, one name in several places is one finding, the
      cost per pull request is acceptable. Nothing of it goes into this repository.
