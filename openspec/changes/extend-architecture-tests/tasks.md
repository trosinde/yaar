# Tasks: extend-architecture-tests

- [x] 1.1 The four direct calls go through the application layer. Verify: `ArchitectureTests.Clients_read_shared_data_only_through_the_application_layer`.
- [x] 1.2 List of files that clients may write, with reasons and without dead entries. Verify: `ArchitectureTests.Clients_write_only_their_own_files`, `The_list_of_files_that_write_has_no_dead_entry`.
- [x] 2.1 Decision 103, roadmap row 13k, `docs/architecture.md`. Verify: docs check in CI.
- [x] Docs: not affected – calls moved between layers, nothing users see changes.
