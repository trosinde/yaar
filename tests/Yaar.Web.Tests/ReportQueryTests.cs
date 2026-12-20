using Yaar.Application;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>Period and options of a report from the address, checked on the server (change add-web-reporting, design D3).</summary>
public sealed class ReportQueryTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);

    [Fact]
    public void Defaults_are_the_last_90_days_released_by_path_in_the_first_repository()
    {
        var query = ReportQuery.Read(null, null, null, null, null, null, null, Today, 2);

        Assert.Equal(new ReportPeriod(Today.AddDays(-90), Today), query.Period);
        Assert.False(query.IncludeOpen);
        Assert.Null(query.Scope);
        Assert.False(query.Compare);
        Assert.Equal("path", query.Group);
        Assert.Equal(0, query.Repository);
    }

    [Fact]
    public void Valid_values_are_taken_and_written_back()
    {
        var query = ReportQuery.Read("2026-10-01", "2026-12-01", "1", "observe", "1", "team", "1", Today, 2);

        Assert.Equal(new ReportPeriod(new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 1)), query.Period);
        Assert.True(query.IncludeOpen);
        Assert.Equal(QualityScope.ReleasedAndObserve, query.Scope);
        Assert.True(query.Compare);
        Assert.Equal("team", query.Group);
        Assert.Equal(1, query.Repository);
        Assert.Equal("from=2026-10-01&to=2026-12-01&open=1&scope=observe&compare=1&group=team&repo=1", query.ToQuery());
    }

    [Theory]
    [InlineData("2020-01-01", "2026-12-01")]
    [InlineData("2026-12-10", "2026-12-01")]
    [InlineData("not a date", "<script>")]
    public void Wrong_or_too_long_periods_fall_back(string from, string to)
    {
        var query = ReportQuery.Read(from, to, "yes", "all", "x", "person", "7", Today, 2);

        Assert.True(query.Period.To <= Today);
        Assert.True(query.Period.To.DayNumber - query.Period.From.DayNumber <= 3 * 366);
        Assert.Null(query.Scope);
        Assert.Equal("path", query.Group);
        Assert.Equal(0, query.Repository);
    }

    [Fact]
    public void A_quality_job_keeps_its_options_through_text()
    {
        var job = new QualityJob(new ReportPeriod(new DateOnly(2026, 9, 21), Today), true, QualityScope.Released);

        Assert.Equal(job, QualityJob.Parse(job.ToString()));
        Assert.Equal(job with { Scope = null }, QualityJob.Parse((job with { Scope = null }).ToString()));
        Assert.Throws<InvalidOperationException>(() => QualityJob.Parse("nonsense"));
    }
}
