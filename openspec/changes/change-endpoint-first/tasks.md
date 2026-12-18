# Tasks: change-endpoint-first

- [x] 1.1 `ModelCatalog`: Copilot models are the fallback provider; `Require` prefers the endpoint, `Fallback` finds the same Copilot model. Verify: `ModelAccessTests.Same_model_of_another_provider_is_found_by_name`.
- [x] 1.2 `ModelGateway`: on an endpoint failure the same Copilot model answers once, the result names it; an invalid answer is not retried. Verify: `ModelAccessTests.Failing_endpoint_falls_back_to_the_same_copilot_model`.
- [x] 1.3 Setup text, docs, decision 38. Verify: `ManualTests`, review in the pull request.
- [ ] 2.1 The owner runs the gym with both sources while the endpoint budget is used up. Verify: the runs are answered through Copilot instead of failing; with budget, the endpoint answers.
