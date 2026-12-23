using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Yaar.Application.Tests;

/// <summary>The layers of decision 43: core, application layer, clients. Fails when a reference or a piece of
/// infrastructure ends up in the wrong layer.</summary>
public sealed partial class ArchitectureTests
{
    private static readonly string Root = FindRoot();

    [Fact]
    public void Core_references_no_other_yaar_project()
    {
        Assert.Empty(References("src/Yaar.Core/Yaar.Core.csproj"));
    }

    [Fact]
    public void Copilot_references_only_the_core()
    {
        Assert.Equal(new[] { "Yaar.Core" }, References("src/Yaar.Copilot/Yaar.Copilot.csproj"));
    }

    [Fact]
    public void Application_references_core_and_copilot()
    {
        Assert.Equal(new[] { "Yaar.Copilot", "Yaar.Core" }, References("src/Yaar.Application/Yaar.Application.csproj"));
    }

    [Fact]
    public void Command_line_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yaar.Application" }, References("src/Yaar.Cli/Yaar.Cli.csproj"));
    }

    [Fact]
    public void Manager_core_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yaar.Application" }, References("src/Yaar.Manager.Core/Yaar.Manager.Core.csproj"));
    }

    [Fact]
    public void Manager_references_only_its_core_and_the_application_layer()
    {
        Assert.Equal(new[] { "Yaar.Application", "Yaar.Manager.Core" }, References("src/Yaar.Manager/Yaar.Manager.csproj"));
    }

    [Fact]
    public void Web_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yaar.Application" }, References("src/Yaar.Web/Yaar.Web.csproj"));
    }

    [Fact]
    public void Web_builds_no_infrastructure() => Assert.Empty(InfrastructureIn("Yaar.Web"));

    [Fact]
    public void Core_assembly_does_not_know_copilot()
    {
        var names = typeof(Yaar.Core.RuleLoader).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Yaar.Copilot", names);
        Assert.DoesNotContain("Yaar.Application", names);
    }

    [Fact]
    public void Command_line_builds_no_infrastructure() => Assert.Empty(InfrastructureIn("Yaar.Cli"));

    [Fact]
    public void Manager_builds_no_infrastructure()
    {
        Assert.Empty(InfrastructureIn("Yaar.Manager.Core"));
        Assert.Empty(InfrastructureIn("Yaar.Manager"));
    }

    /// <summary>Change unify-finding-decisions: deciding on a finding is one workflow, <c>FindingDecisions</c>. A client that
    /// matches decisions to findings, withdraws comments or writes the decision file itself starts a second one.</summary>
    [Theory]
    [InlineData("Yaar.Cli")]
    [InlineData("Yaar.Manager.Core")]
    [InlineData("Yaar.Manager")]
    [InlineData("Yaar.Web")]
    public void Clients_decide_findings_only_through_the_application_layer(string project) => Assert.Empty(LinesIn(project, OwnDecisions()));

    /// <summary>Change extend-architecture-tests: a client that reads rules, settings, reviews or the cache with the classes of the core
    /// answers a question its own way; the others then answer it differently.</summary>
    [Theory]
    [InlineData("Yaar.Cli")]
    [InlineData("Yaar.Manager.Core")]
    [InlineData("Yaar.Manager")]
    [InlineData("Yaar.Web")]
    public void Clients_read_shared_data_only_through_the_application_layer(string project) => Assert.Empty(LinesIn(project, SharedData()));

    /// <summary>The only files of the clients that write files, each with what it writes. A new entry needs a reason: data the
    /// programs share belongs into the application layer.</summary>
    private static readonly Dictionary<string, string> OwnFiles = new(StringComparer.Ordinal)
    {
        ["ReportCommand.cs"] = "the report, into the file the person names",
        ["ReportingPages.cs"] = "the exported quality report",
        ["CostsPageViewModel.cs"] = "the exported cost report",
        ["ManagerContext.cs"] = "the window's own state (chosen project, size)",
        ["CertificateStore.cs"] = "the TLS certificate of YAAR Web",
    };

    [Theory]
    [InlineData("Yaar.Cli")]
    [InlineData("Yaar.Manager.Core")]
    [InlineData("Yaar.Manager")]
    [InlineData("Yaar.Web")]
    public void Clients_write_only_their_own_files(string project) =>
        Assert.DoesNotContain(LinesIn(project, FileWrite()), l => !OwnFiles.ContainsKey(l[..l.IndexOf(':', StringComparison.Ordinal)]));

    /// <summary>One door to a page (change add-back-navigation, D9): only <c>Show</c> of the window sets it, and it writes the history.</summary>
    [Fact]
    public void Manager_shows_a_page_only_through_its_history()
    {
        var lines = File.ReadAllLines(Path.Join(Root, "src", "Yaar.Manager.Core", "MainViewModel.cs"));
        var setters = lines.Select((text, index) => (Text: text, Index: index)).Where(l => PageSetter().IsMatch(l.Text)).ToList();
        Assert.True(setters.Count == 1, "Page is set outside of Show: " + string.Join(", ", setters.Select(l => $"line {l.Index + 1}")));
        var method = lines.Take(setters[0].Index).Last(l => l.StartsWith("    private ", StringComparison.Ordinal) || l.StartsWith("    public ", StringComparison.Ordinal));
        Assert.Contains(" void Show(PageStep ", method, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^\s+(Page|_page) = ")]
    private static partial Regex PageSetter();

    [Fact]
    public void The_list_of_files_that_write_has_no_dead_entry()
    {
        var writing = new[] { "Yaar.Cli", "Yaar.Manager.Core", "Yaar.Manager", "Yaar.Web" }
            .SelectMany(p => LinesIn(p, FileWrite())).Select(l => l[..l.IndexOf(':', StringComparison.Ordinal)]).ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain(OwnFiles.Keys, f => !writing.Contains(f));
    }

    /// <summary>Change unify-review-schedule: "reviewed already?" was answered in seven places. Only <c>ReviewSchedule</c> compares the commit of
    /// a saved review with the one of the pull request.</summary>
    [Theory]
    [InlineData("Yaar.Application")]
    [InlineData("Yaar.Cli")]
    [InlineData("Yaar.Manager.Core")]
    [InlineData("Yaar.Web")]
    public void Only_the_schedule_says_whether_a_review_is_current(string project) =>
        Assert.DoesNotContain(LinesIn(project, CommitComparison()), l => !l.StartsWith("ReviewSchedule.cs:", StringComparison.Ordinal));

    private static List<string> InfrastructureIn(string project) => LinesIn(project, Infrastructure());

    private static List<string> LinesIn(string project, Regex pattern) =>
        Directory.EnumerateFiles(Path.Join(Root, "src", project), "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".cs" or ".razor")
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetFileName(f), Number: i + 1, Line: line)))
            .Where(l => pattern.IsMatch(l.Line))
            .Select(l => $"{l.File}:{l.Number}: {l.Line.Trim()}")
            .ToList();

    [GeneratedRegex(@"new\s+(GitRunner|RepoCache|CacheMaintenance|HttpClient|HttpClientHandler|ModelGateway|ModelAccess|CopilotBackend|ProtectedKeyStore|AzureDevOpsHost|RuleRepository|UsageOutbox|StatsBranch|GymRuns|GymMeasure|GymRelease|GymClassify|Reviewer)\b|Yaar\.Copilot")]
    private static partial Regex Infrastructure();

    [GeneratedRegex(@"\bTriageStore\.|\bTriageMatch\.(Assign|FromComments|CommentThreads|TakeBackCase|State)\b|\.Withdraw\(|\bPostCommentAsync\b|\bCloseThreadAsync\b")]
    private static partial Regex OwnDecisions();

    [GeneratedRegex(@"\b(RuleLoader|RuleWiki|RuleFileWriter|ReviewStore|GymResults|CacheLayout|SharedFile)\.(?!EnvironmentVariable\b)\w|\b(YaarConfig|ProjectSettings)\.(Load|Save|Find|Remove)\b|\bModelSettings\.Load\b")]
    private static partial Regex SharedData();

    [GeneratedRegex(@"\bFile\.(Write|Append|Create|Open|Move|Copy|Replace)\w*\(|new\s+(FileStream|StreamWriter)\b")]
    private static partial Regex FileWrite();

    [GeneratedRegex(@"(\bpr|[pP]ullRequest|\bp)\.SourceCommit\b.*\.Equals|\.Equals\(.*(\bpr|[pP]ullRequest|\bp)\.SourceCommit\b")]
    private static partial Regex CommitComparison();

    private static string[] References(string project) =>
        XDocument.Load(Path.Join(Root, project)).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found");
    }
}
