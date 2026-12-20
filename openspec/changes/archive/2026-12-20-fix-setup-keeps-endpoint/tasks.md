# Tasks: fix-setup-keeps-endpoint

- [x] 1.1 Source 2 switches the endpoint off instead of deleting `baseUrl`; 1 and 3 switch it on. Verify: `SetupCommandTests.Model_source_copilot_only_switches_the_endpoint_off_and_keeps_its_url`.
- [x] 1.2 Flag only while Copilot is on; invalid flag is a readable error; `copilot off` removes it. Verify: `SetupCommandTests.Endpoint_switched_off_counts_only_while_copilot_is_on`.
- [x] 1.3 Docs. Verify: review in the pull request.
- [ ] 2.1 The owner adds the gateway URL again once (`yade setup`, source 3), then switches 2 and back to 3. Verify: `yade models list` shows the gateway models again without typing the URL.
