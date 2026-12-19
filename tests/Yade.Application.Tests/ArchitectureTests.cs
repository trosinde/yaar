using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Yade.Application.Tests;

/// <summary>The layers of decision 43: core, application layer, clients. Fails when a reference or a piece of
/// infrastructure ends up in the wrong layer.</summary>
public sealed partial class ArchitectureTests
{
    private static readonly string Root = FindRoot();

    [Fact]
    public void Core_references_no_other_yade_project()
    {
        Assert.Empty(References("src/Yade.Core/Yade.Core.csproj"));
    }

    [Fact]
    public void Copilot_references_only_the_core()
    {
        Assert.Equal(new[] { "Yade.Core" }, References("src/Yade.Copilot/Yade.Copilot.csproj"));
    }

    [Fact]
    public void Application_references_core_and_copilot()
    {
        Assert.Equal(new[] { "Yade.Copilot", "Yade.Core" }, References("src/Yade.Application/Yade.Application.csproj"));
    }

    [Fact]
    public void Command_line_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yade.Application" }, References("src/Yade.Cli/Yade.Cli.csproj"));
    }

    [Fact]
    public void Manager_core_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yade.Application" }, References("src/Yade.Manager.Core/Yade.Manager.Core.csproj"));
    }

    [Fact]
    public void Manager_references_only_its_core_and_the_application_layer()
    {
        Assert.Equal(new[] { "Yade.Application", "Yade.Manager.Core" }, References("src/Yade.Manager/Yade.Manager.csproj"));
    }

    [Fact]
    public void Web_references_only_the_application_layer()
    {
        Assert.Equal(new[] { "Yade.Application" }, References("src/Yade.Web/Yade.Web.csproj"));
    }

    [Fact]
    public void Web_builds_no_infrastructure() => Assert.Empty(InfrastructureIn("Yade.Web"));

    [Fact]
    public void Core_assembly_does_not_know_copilot()
    {
        var names = typeof(Yade.Core.RuleLoader).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Yade.Copilot", names);
        Assert.DoesNotContain("Yade.Application", names);
    }

    [Fact]
    public void Command_line_builds_no_infrastructure() => Assert.Empty(InfrastructureIn("Yade.Cli"));

    [Fact]
    public void Manager_builds_no_infrastructure()
    {
        Assert.Empty(InfrastructureIn("Yade.Manager.Core"));
        Assert.Empty(InfrastructureIn("Yade.Manager"));
    }

    private static List<string> InfrastructureIn(string project) =>
        Directory.EnumerateFiles(Path.Join(Root, "src", project), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetFileName(f), Number: i + 1, Line: line)))
            .Where(l => Infrastructure().IsMatch(l.Line))
            .Select(l => $"{l.File}:{l.Number}: {l.Line.Trim()}")
            .ToList();

    [GeneratedRegex(@"new\s+(GitRunner|RepoCache|CacheMaintenance|HttpClient|HttpClientHandler|ModelGateway|ModelAccess|CopilotBackend|ProtectedKeyStore|AzureDevOpsHost|RuleRepository|UsageOutbox|StatsBranch|GymRuns|GymMeasure|GymRelease|GymClassify|Reviewer)\b|Yade\.Copilot")]
    private static partial Regex Infrastructure();

    private static string[] References(string project) =>
        XDocument.Load(Path.Join(Root, project)).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found");
    }
}
