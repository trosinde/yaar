# Tasks: add-drawio-review

- [x] 1.1 Read the diagram from the PNG in every form of D1 and describe it (D2, D5). Verify: `DrawioPngTests`.
- [x] 1.2 Change of the diagram in the diff of review and gym (D3). Verify: `ChangeDiffTests`, `CaseInputTests`.
- [x] 1.3 `read_file`, check of quotes and excerpt use the text (D4). Verify: `ChangeDiffTests`, `ReviewerTests`.
- [x] 1.4 Finding without a line number (D4). Verify: `ReviewerTests.Finding_in_a_diagram_quotes_the_connection_and_has_no_line`.
- [x] 1.5 Manual chapter 8, architecture, concept, decision 126, roadmap. Verify: `ManualTests`, `build/check-docs.py`.
- [ ] 1.6 Owner tries a pull request with a real diagram. Verify: a rule with `applies_to: ["**/*.png"]` reports a forbidden connection.
