# Improve a rule on a pull request

You have a rule – new or not yet good enough – and a real pull request where it should find something, or where it
found something wrong. Try the rule there. **Nothing is posted** in this mode.

Ask your assistant:

```text
try DEMO-001 on pull request 42 in demo
```

The skill `yade-improve` then:

1. runs only this rule on the pull request (one model call):

   ```text
   yade review run --project demo --pr 42 --rule DEMO-001
   ```

2. shows each finding with the code around it, the line marked `>>`:

   ```text
   ### [1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.
   Fix: Log it.
        9 |             queue.Dequeue().Process();
       10 |         }
   >>   11 |         catch (InvalidOperationException)
       12 |         {
       13 |             // ignored
   ```

3. asks you for each finding: **correct**, **wrong** or **skip**. A wrong finding becomes a good test case:

   ```text
   yade review false-positive --project demo --pr 42 --finding 1
   ```

4. asks whether the rule missed something. You give file and line; it becomes a bad test case:

   ```text
   yade review missed --project demo --pr 42 --rule DEMO-001 --file src/Demo/OrderWorker.cs --line 40
   ```

5. proposes a change to the rule text (Instructions, Fail when, Do not flag) – you decide – and runs the rule again.

When you are satisfied, measure the rule in the gym ([next chapter](07-gym.md)). The new test cases go with it.

Only the changed files of the pull request are fetched from the server, and further files only when the model asks
for them.
