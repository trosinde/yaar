# Expected findings

Synthetic test cases for the demo rules. Each `##` section is a rule id, each `###` section one case:
`expect: finding` (bad case, the rule must report it) or `expect: clean` (good case, it must not).
A dry-run case holds its files as code blocks, each after a `- file:` line. A pull request case names
`repo`, `ref`, `base` and `head` instead.

## DEMO-001

### bad: exception swallowed
- expect: finding
- file: src/Demo/OrderWorker.cs
- line: 11

```csharp
namespace Demo;

public sealed class OrderWorker(IOrderQueue queue)
{
    public void ProcessNext()
    {
        try
        {
            queue.Dequeue().Process();
        }
        catch (InvalidOperationException)
        {
            // ignored
        }
    }
}
```

### good: exception logged
- expect: clean
- file: src/Demo/OrderWorker.cs

```csharp
namespace Demo;

public sealed class OrderWorker(IOrderQueue queue, ILogger<OrderWorker> logger)
{
    public void ProcessNext()
    {
        try
        {
            queue.Dequeue().Process();
        }
        catch (InvalidOperationException ex)
        {
            logger.LogError(ex, "Processing the next order failed.");
            throw;
        }
    }
}
```

### good: cancellation during shutdown
- expect: clean
- file: src/Demo/Poller.cs

```csharp
namespace Demo;

public sealed class Poller(IOrderQueue queue)
{
    public async Task RunAsync(CancellationToken token)
    {
        try
        {
            await queue.WaitAsync(token);
        }
        catch (OperationCanceledException)
        {
            // Expected during shutdown.
        }
    }
}
```
