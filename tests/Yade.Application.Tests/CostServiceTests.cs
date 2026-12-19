namespace Yade.Application.Tests;

/// <summary>Reading the costs in steps that can be stopped (change polish-manager-second-test).</summary>
public sealed class CostServiceTests : IDisposable
{
    private readonly ReviewFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Read_reports_its_steps_and_is_fresh_afterwards()
    {
        _fixture.RulesWithRemote();
        var service = new CostService(_fixture.Environment());
        var now = DateTimeOffset.Now;
        var steps = new Steps();
        Assert.False(CostService.IsFresh(_fixture.Project, now));

        var overview = service.Overview(_fixture.Project, refresh: false, null, now, Path.Join(_fixture.Root, "stats"), steps, TestContext.Current.CancellationToken);

        Assert.Null(overview.Warning);
        Assert.Equal("fetching the usage records …", steps.Seen[0].Text);
        Assert.Equal("reading the history of the rules …", steps.Seen[^1].Text);
        Assert.Equal(steps.Seen.Select(s => s.Fraction).Order(), steps.Seen.Select(s => s.Fraction));
        Assert.True(overview.Report.Development.Created > 0);
        Assert.True(CostService.IsFresh(_fixture.Project, now));
        Assert.False(CostService.IsFresh(_fixture.Project, now + CostService.MaxAge + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void Stop_ends_the_read_and_keeps_nothing()
    {
        _fixture.RulesWithRemote();
        var service = new CostService(_fixture.Environment());
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            service.Overview(_fixture.Project, refresh: true, null, DateTimeOffset.Now, Path.Join(_fixture.Root, "stats"), null, stop.Token));
        Assert.False(CostService.IsFresh(_fixture.Project, DateTimeOffset.Now));
    }

    private sealed class Steps : IProgress<CostStep>
    {
        public List<CostStep> Seen { get; } = [];

        public void Report(CostStep value) => Seen.Add(value);
    }
}
