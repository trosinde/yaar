# Projects

A project ties together what YADE needs for one product:

- the **code repository** in Azure DevOps and the **target branch** – only pull requests into this branch are reviewed,
- the **rule repository** and its **branch** – the rules of that branch apply,
- the **models** the gym compares and the **default model** for rules without their own model.

Projects are stored for your Windows user only (`%LOCALAPPDATA%\yade\projects.json`). Every command takes
`--project <name>`, and your assistant uses the project name you say.

## Add a project

```text
yade projects add
```

YADE asks step by step, checks every answer right away and saves only at the end:

```text
  Project name: demo
1/4 Source code
  Azure DevOps repository URL: https://devops.example.local/tfs/DefaultCollection/Demo/_git/app
  Checking access ... ok (Windows sign-in), default branch main, 3 open pull requests
  Target branch – only pull requests into this branch are reviewed [main]:
2/4 Rule repository
  Git URL of the rule repository, or Enter for a local folder: https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules
  Checking access ... ok, branches: main, develop
  Rule branch [main]:
  Working folder for the rules [C:\Users\me\AppData\Local\yade\rules\demo]:
  Cloning ... cloned, on main (abc1234)
  Checking rules ... 4 rules: 1 released, 1 observe, 2 draft; 0 errors; 2 with test cases
3/4 Models
  Models of the gym (yade.json in the rule repository): model-a, model-b
  ...
  Default model for rules without their own model: model-a
  ...
4/4 Summary
  Name           demo
  Code           https://devops.example.local/tfs/DefaultCollection/Demo/_git/app
  Target branch  main
  Rules          https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules
  Rule branch    main
  Rule folder    C:\Users\me\AppData\Local\yade\rules\demo
  Gym models     model-a, model-b
  Default model  model-a
  Save? [Y/n]
```

Tips:

- **Repository URL**: copy it from the browser when you look at the files of the repository; it contains `/_git/`.
- **Rule repository**: a git URL is cloned into a working folder for you. If you already have a clone, press Enter and
  give its folder.
- **Models**: lists show numbers; type the numbers you want (for example `1,3`) or press Enter to keep the current ones.
  The current models are marked with `*`.

## Change, show, remove

```text
yade projects                    list all projects
yade projects show demo          show the summary of one project
yade projects edit demo          the same questions, the stored values as defaults (Enter keeps them)
yade projects sync demo          fetch the newest rules of the rule branch
yade projects remove demo        forget the project (deletes nothing in the repositories)
```

## The rule branch

YADE never switches branches in your rule folder. If you checked out another branch there, every command with
`--project` stops and tells you what to do:

```text
error: rule folder is on 'feature/x', project expects 'main': git checkout main
```

`yade projects sync demo` fetches new rules; it only fast-forwards and stops if you have local changes.
