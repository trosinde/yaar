using Yaar.Core;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>The performance of the rules of a project (change add-performance-reporting, decision 122): from the usage records
/// the cost page counts, so reading it costs nothing.</summary>
public sealed class PerformanceService(YaarEnvironment environment)
{
    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>The report of <paramref name="project"/> as of <paramref name="now"/>; <paramref name="refresh"/> reads the rule
    /// repository again.</summary>
    public PerformanceReport Report(Project project, bool refresh, DateTimeOffset now, string? statsFolder = null, CancellationToken cancel = default) =>
        PerformanceReport.Build(new CostService(_environment).Records(project, refresh, now, statsFolder, cancel), now);
}
