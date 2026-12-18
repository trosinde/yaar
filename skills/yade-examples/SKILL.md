---
name: yade-examples
description: Make sure every YADE rule has a synthetic bad and good code example and write them into the rule file. Use when the user wants examples in the rules, wants to prepare rules for the wiki, or a release fails because examples are missing ("add examples to the rules", "DEMO-001 has no examples").
---

# YADE examples

Each rule shows one bad and one good example in its section `## Examples` (decision 44). The examples are copies of
synthetic test cases with code from `evaluation/expected-findings.md`, so they are measured. The section never goes to
the model. Runs the `yade` command line. Never pushes.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one.
2. **Check.** `yade rules examples --project <name>` (or `<rule-id>` for one rule). It writes the examples where a rule
   has a synthetic bad and good case and lists the rules where one is missing. Show its output unchanged.
3. **Missing cases.** For each rule without a synthetic case:
   - Read the rule and its cases in `evaluation/expected-findings.md`. Cases of real pull requests hold no code; they
     can be the model for a synthetic case, but never copy code from a real project.
   - Write a small synthetic file with the user: for a bad case code that breaks the rule at one line, for a good case
     code that follows it (ideally close to the bad one). Show it and let the user agree.
   - Add it: `yade gym add-case --project <name> <rule-id> --name "bad: <short name>" --expect finding --file <path in case> --from <local file> --line <n>`
     or `--name "good: <short name>" --expect clean` without `--line`.
4. **Measure again.** New cases make the last measurement outdated. Ask before measuring (it costs model calls), then
   continue with `yade-gym` (measure, release). Releasing as `released` needs both examples; it writes them itself.
5. **Write.** Run step 2 again. Tell the user the rule files changed and are not committed.

## Rules

- Only synthetic code; never code, names or URLs of a real project.
- Never edit `## Examples` by hand; it is rewritten from the cases.
