using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;

namespace Yade.Application.Tests;

/// <summary>What the manager needs from the application layer (change add-manager-shell, design D4): project checks
/// without a console, the OpenCode check and the installer steps.</summary>
public sealed class ManagerSupportTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public ManagerSupportTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_temp, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_temp, recursive: true);
    }

    [Fact]
    public void Code_repository_check_lists_branches_and_open_pull_requests()
    {
        var service = new ProjectService(new YadeEnvironment(_ => null, null, new Azure(failPullRequests: false)));

        var check = service.CheckCodeRepository(Repo);

        Assert.Equal("main", check.DefaultBranch);
        Assert.Equal(new[] { "develop", "main" }, check.Branches);
        Assert.Equal(0, check.OpenPullRequests);
        Assert.Null(check.PullRequestProblem);
        Assert.Equal("Windows sign-in", check.SignIn);
    }

    [Fact]
    public void Code_repository_check_names_why_pull_requests_are_not_readable()
    {
        var service = new ProjectService(new YadeEnvironment(_ => null, null, new Azure(failPullRequests: true)));

        var check = service.CheckCodeRepository(Repo);

        Assert.Null(check.OpenPullRequests);
        Assert.False(string.IsNullOrEmpty(check.PullRequestProblem));
        Assert.Equal(new[] { "develop", "main" }, check.Branches);
    }

    [Fact]
    public void Replace_checks_like_add_and_drops_the_old_name()
    {
        var file = Path.Join(_temp, "projects.json");
        var rules = Directory.CreateDirectory(Path.Join(_temp, "rules")).FullName;
        var service = new ProjectService(new YadeEnvironment(_ => null));
        var old = service.Add(file, new ProjectRequest("app", Repo, null, rules, null, null, _temp));

        Assert.Throws<InvalidOperationException>(() =>
            service.Replace(file, new ProjectRequest("app2", Repo, null, Path.Join(_temp, "missing"), null, null, _temp), old));
        Assert.Equal("app", Assert.Single(ProjectService.List(file)).Name);

        service.Replace(file, new ProjectRequest("app2", Repo, null, rules, null, null, _temp), old);
        Assert.Equal("app2", Assert.Single(ProjectService.List(file)).Name);
    }

    [Fact]
    public void Rules_repository_check_clone_and_local_folder_use_git()
    {
        var bare = BareRepository();
        var service = new ProjectService(new YadeEnvironment(_ => null));

        var remote = service.CheckRulesRepository(bare);
        Assert.Equal("main", remote.DefaultBranch);
        Assert.Contains("main", remote.Branches);

        var folder = Path.Join(_temp, "rules");
        var prepared = service.PrepareRulesFolder(bare, "main", folder);
        Assert.False(string.IsNullOrEmpty(prepared.Result));
        Assert.False(string.IsNullOrEmpty(prepared.Head));

        var local = service.LocalRulesFolder(folder);
        Assert.True(local.IsGitWorkTree);
        Assert.Equal("main", local.CurrentBranch);

        var plain = Directory.CreateDirectory(Path.Join(_temp, "plain")).FullName;
        Assert.False(service.LocalRulesFolder(plain).IsGitWorkTree);
    }

    [Fact]
    public void OpenCode_is_found_as_desktop_program_or_on_the_path()
    {
        var skills = Path.Join(_temp, "skills");
        Directory.CreateDirectory(Path.Join(skills, "yade-review"));
        File.WriteAllText(Path.Join(skills, "yade-review", "SKILL.md"), "x");
        Directory.CreateDirectory(Path.Join(skills, "other-skill"));
        var bin = Directory.CreateDirectory(Path.Join(_temp, "bin")).FullName;

        var none = new AssistantService(() => ["Git", "Notepad++"], _ => bin, skills).Detect();
        Assert.False(none.OpenCodeFound);
        Assert.Equal(1, none.YadeSkills);

        var desktop = new AssistantService(() => ["OpenCode 2.5.1"], _ => bin, skills).Detect();
        Assert.True(desktop.OpenCodeDesktop);
        Assert.True(desktop.OpenCodeFound);

        // Installed without admin rights: other display names, the link or the program folder (owner test 19.12.2026).
        foreach (var name in new[] { "@opencode-ai/desktop", "opencode", "opencode:// link", "opencode-desktop" })
        {
            Assert.True(new AssistantService(() => [name], _ => bin, skills).Detect().OpenCodeDesktop, name);
        }

        File.WriteAllText(Path.Join(bin, "opencode.exe"), "");
        var onPath = new AssistantService(() => [], _ => bin, skills).Detect();
        Assert.Equal(Path.Join(bin, "opencode.exe"), onPath.OpenCodeOnPath);
        Assert.Equal("https://opencode.ai/download", AssistantService.DownloadUrl);
    }

    [Fact]
    public void Installer_adds_the_folder_to_the_path_once_and_removes_it_again()
    {
        var path = @"C:\Tools;C:\Other";
        var install = new InstallService(() => path, p => path = p);
        const string Folder = @"C:\Users\me\AppData\Local\Yade\current";

        Assert.True(install.AddToPath(Folder));
        Assert.False(install.AddToPath(Folder + "\\"));
        Assert.Equal(@"C:\Tools;C:\Other;" + Folder, path);

        Assert.True(install.RemoveFromPath(Folder));
        Assert.Equal(@"C:\Tools;C:\Other", path);
        Assert.False(install.RemoveFromPath(Folder));
    }

    [Fact]
    public void Installer_copies_the_skills_and_removes_only_yade_skills()
    {
        var source = Path.Join(_temp, "package", "skills");
        Directory.CreateDirectory(Path.Join(source, "yade-gym"));
        File.WriteAllText(Path.Join(source, "yade-gym", "SKILL.md"), "---\nname: yade-gym\n---\n");
        var target = Path.Join(_temp, "agents", "skills");
        Directory.CreateDirectory(Path.Join(target, "someone-elses"));

        Assert.Equal(1, InstallService.InstallSkills(source, target));
        Assert.True(File.Exists(Path.Join(target, "yade-gym", "SKILL.md")));

        Assert.Equal(1, InstallService.RemoveSkills(target));
        Assert.False(Directory.Exists(Path.Join(target, "yade-gym")));
        Assert.True(Directory.Exists(Path.Join(target, "someone-elses")));
    }

    private string BareRepository()
    {
        var work = Path.Join(_temp, "work");
        var bare = Path.Join(_temp, "rules.git");
        Git(_temp, "init", "-q", "-b", "main", work);
        File.WriteAllText(Path.Join(work, "README.md"), "rules");
        Git(work, "add", "-A");
        Git(work, "-c", "user.name=t", "-c", "user.email=t@example.local", "commit", "-qm", "start");
        Git(_temp, "clone", "-q", "--bare", work, bare);
        return bare;
    }

    private static void Git(string dir, params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = dir, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, process.StandardError.ReadToEnd());
    }

    private sealed class Azure(bool failPullRequests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) && failPullRequests)
            {
                return Task.FromResult(Reply(HttpStatusCode.InternalServerError, new StringContent("broken list")));
            }

            var json = path.EndsWith("/refs", StringComparison.Ordinal) ? """{"value":[{"name":"refs/heads/develop"},{"name":"refs/heads/main"}]}"""
                : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) ? """{"value":[]}"""
                : """{"defaultBranch":"refs/heads/main"}""";
            return Task.FromResult(Reply(HttpStatusCode.OK, new StringContent(json, Encoding.UTF8, "application/json")));
        }

        /// <summary>The response goes to the caller, which disposes it.</summary>
        private static HttpResponseMessage Reply(HttpStatusCode status, HttpContent content) =>
            new(status) { Content = content };
    }
}
