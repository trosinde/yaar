# Tasks: add-rule-templates

- [x] 1.1 `RuleTemplates` (Core): template from the rule format, own block, category sections, id prefix, "has instructions". Verify: `RuleTemplateTests.Prefix_and_instructions`.
- [x] 1.2 `RuleTemplateService` (Application): plan, write, publish; template name kept; hand-written copy. Verify: `RuleTemplateTests` (first update, own text, hand-written template, instructions).
- [x] 1.3 `yade rules template <root> [--write | --publish]`. Verify: `RulesValidateTests.Template_without_flag_only_shows_what_would_change`.
- [x] 1.4 Manager rules page: "Update template" with question, commit and push as a job; categories without instructions. Verify: CI build; owner with his rule repository.
- [x] 1.5 Skill `yade-new-rule`; `yade-wiki` text after decision 59. Verify: review in the pull request; owner writes one rule in OpenCode.
- [x] 1.6 Decision 60, manual chapter 06, `docs/rules.md`. Verify: review in the pull request.
- [x] 1.7 `yade rules validate` warns when the template is older than the format (exit code unchanged). Verify: `RulesValidateTests.Validate_warns_when_the_template_is_older_than_the_rule_format`.
