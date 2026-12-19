using System.Diagnostics;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Core.Models;
using Yade.Manager.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Tests;

/// <summary>A data folder in the temp folder with the manager's context on it; synthetic data only.</summary>
internal sealed class TestManager : IDisposable
{
    public const string CodeRepository = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";

    public TestManager()
    {
        Directory.CreateDirectory(Root);
        Variables[ProjectSettings.EnvironmentVariable] = Path.Join(Root, "projects.json");
        Variables["YADE_MODELS"] = Path.Join(Root, "models.json");
        Variables["YADE_CACHE"] = Path.Join(Root, "cache");
        Variables[DiagnosticLog.EnvironmentVariable] = Path.Join(Root, "logs");
        Variables["YADE_GYM_RUNS"] = Path.Join(Root, "gym-runs");
        Skills = Path.Join(Root, "skills");
    }

    public string Root { get; } = Path.Join(Path.GetTempPath(), "yade-manager-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public Dictionary<string, string?> Variables { get; } = [];

    public FakeShell Shell { get; } = new();

    public MemoryKeyStore Keys { get; } = new();

    public List<string> InstalledPrograms { get; } = [];

    public string Skills { get; }

    /// <summary>A fake model endpoint for measurements; null means no network calls are expected.</summary>
    public HttpMessageHandler? Endpoint { get; set; }

    public ManagerContext Context() =>
        new(new YadeEnvironment(name => Variables.GetValueOrDefault(name), Keys, Endpoint), Shell, new InlineDispatcher(),
            new AssistantService(() => InstalledPrograms, name => Variables.GetValueOrDefault(name), Skills));

    /// <summary>A model settings file with an endpoint, so the setup assistant is not needed.</summary>
    public TestManager WithModels()
    {
        SetupService.SetEndpoint(Variables["YADE_MODELS"]!, "https://llm.example.local");
        return this;
    }

    /// <summary>A project on a copy of the demo rules (not a git work tree).</summary>
    public TestManager WithProject(string name, string? rules = null, string? rulesBranch = null)
    {
        ProjectSettings.Save(Variables[ProjectSettings.EnvironmentVariable]!,
            new Project(name, CodeRepository, rules ?? DemoRules(), "main", rulesBranch is null ? null : "https://git.example.local/rules.git", rulesBranch));
        return this;
    }

    public static string DemoRules() => Path.Join(RepositoryRoot(), "demo");

    /// <summary>A copy of the demo rules as a git repository on <c>main</c> with one commit, for releases.</summary>
    public string DemoCopy()
    {
        var target = Path.Join(Root, "rules-demo");
        foreach (var file in Directory.EnumerateFiles(DemoRules(), "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(DemoRules(), file);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Join(target, relative))!);
            File.Copy(file, Path.Join(target, relative));
        }

        Git(target, "init", "-b", "main");
        Git(target, "config", "user.email", "test@example.local");
        Git(target, "config", "user.name", "test");
        Git(target, "config", "commit.gpgsign", "false");
        Git(target, "add", "-A");
        Git(target, "commit", "-m", "demo rules");
        return target;
    }

    /// <summary>Model endpoint and key for a measurement with the fake endpoint.</summary>
    public TestManager WithEndpoint(HttpMessageHandler endpoint)
    {
        WithModels();
        Variables["YADE_API_KEY"] = "synthetic-test-key";
        Endpoint = endpoint;
        return this;
    }

    /// <summary>A git work tree with one commit, checked out on <paramref name="branch"/>.</summary>
    public string GitFolder(string branch)
    {
        var folder = Path.Join(Root, "rules-" + branch);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "README.md"), "synthetic\n");
        Git(folder, "init", "-b", branch);
        Git(folder, "-c", "user.email=test@example.local", "-c", "user.name=test", "add", "-A");
        Git(folder, "-c", "user.email=test@example.local", "-c", "user.name=test", "commit", "-m", "start");
        return folder;
    }

    /// <summary>Deletes the data folder. Pages load in the background (git, file reads); a load that is still running
    /// can hold a file for a moment on Windows, so the delete tries again for a few seconds.</summary>
    public void Dispose()
    {
        for (var attempt = 0; Directory.Exists(Root); attempt++)
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(Root, recursive: true);
                return;
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 50)
            {
                Thread.Sleep(100);
            }
        }
    }

    internal static void Git(string folder, params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found above the test output.");
    }
}

/// <summary>Records what the window would do; answers questions with <see cref="Answer"/>.</summary>
internal sealed class FakeShell : IShell
{
    public List<string> Opened { get; } = [];

    public List<string> Copied { get; } = [];

    public List<string> Questions { get; } = [];

    public bool Answer { get; set; } = true;

    public void OpenUrl(string url) => Opened.Add(url);

    public void CopyText(string text) => Copied.Add(text);

    public List<string> Started { get; } = [];

    public void Start(string program, IReadOnlyList<string> arguments, string workingDirectory) =>
        Started.Add(program + " " + string.Join(" ", arguments));

    public bool Confirm(string question)
    {
        Questions.Add(question);
        return Answer;
    }
}

/// <summary>Key store in memory.</summary>
internal sealed class MemoryKeyStore : IKeyStore
{
    private readonly Dictionary<string, string> _keys = [];

    public string? Read(string target) => _keys.GetValueOrDefault(target);

    public void Write(string target, string secret) => _keys[target] = secret;

    public bool Delete(string target) => _keys.Remove(target);
}

/// <summary>An update feed for the tests.</summary>
internal sealed class FakeUpdates(string current, bool installed) : IUpdateSource
{
    public string? Next { get; set; }

    public bool Fail { get; set; }

    public int Applied { get; private set; }

    public bool? AskedPrerelease { get; private set; }

    public string CurrentVersion => current;

    public bool IsInstalled => installed;

    public Task<string?> CheckAsync(bool prerelease, CancellationToken cancel)
    {
        AskedPrerelease = prerelease;
        return Fail ? throw new HttpRequestException("offline") : Task.FromResult(Next);
    }

    public Task ApplyAsync(CancellationToken cancel)
    {
        Applied++;
        return Task.CompletedTask;
    }
}
