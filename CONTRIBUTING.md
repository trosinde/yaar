# Contributing

1. Work spec-driven with OpenSpec: propose a change under `openspec/changes/`, implement it, archive it.
2. Branch from `main`, open a pull request; `main` accepts squash merges of green pull requests only.
3. Before pushing:
   `dotnet test --solution Yade.slnx -c Release` and `npx @fission-ai/openspec@1.17.0 validate --all --strict`.

## No project data in this repository

YADE is developed neutral first and is only later pointed at real projects on the owner's machine.
Never commit real repository names, URLs, source code, pull requests, review comments, people or rules of a
real project. Use the synthetic demo data under `demo/` and placeholders such as
`https://dev.example.local/org/project` and "Max Muster".
