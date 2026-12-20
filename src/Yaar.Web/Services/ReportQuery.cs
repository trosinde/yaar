using System.Globalization;
using Yaar.Application;

namespace Yaar.Web.Services;

/// <summary>Period and options of a report as the address carries them (change add-web-reporting, design D3), checked on the
/// server: dates as yyyy-MM-dd, at most three years, the repository as the index of the project's code repositories.</summary>
public sealed record ReportQuery(ReportPeriod Period, bool IncludeOpen, QualityScope? Scope, bool Compare, string Group, int Repository)
{
    /// <summary>Default period of every report: the last 90 days.</summary>
    public const int DefaultDays = 90;

    private const int MaxDays = 3 * 366;

    /// <summary>Reads the query; wrong or missing values fall back to the defaults.</summary>
    public static ReportQuery Read(string? from, string? to, string? open, string? scope, string? compare, string? group, string? repo,
        DateOnly today, int repositories)
    {
        var end = Date(to) is { } t && t <= today ? t : today;
        var start = Date(from) is { } f && f <= end && end.DayNumber - f.DayNumber <= MaxDays ? f : end.AddDays(-DefaultDays);
        QualityScope? chosen = scope switch { "released" => QualityScope.Released, "observe" => QualityScope.ReleasedAndObserve, _ => null };
        var index = int.TryParse(repo, NumberStyles.None, CultureInfo.InvariantCulture, out var r) && r >= 0 && r < repositories ? r : 0;
        return new ReportQuery(new ReportPeriod(start, end), open == "1", chosen, compare == "1", group == "team" ? "team" : "path", index);
    }

    /// <summary>The query string of these options, for links and downloads.</summary>
    public string ToQuery() => string.Create(CultureInfo.InvariantCulture,
        $"from={Period.From:yyyy-MM-dd}&to={Period.To:yyyy-MM-dd}&open={(IncludeOpen ? 1 : 0)}&scope={ScopeValue}&compare={(Compare ? 1 : 0)}&group={Group}&repo={Repository}");

    /// <summary>"released", "observe" or "" for the default scope.</summary>
    public string ScopeValue => Scope switch { QualityScope.Released => "released", QualityScope.ReleasedAndObserve => "observe", _ => "" };

    private static DateOnly? Date(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
