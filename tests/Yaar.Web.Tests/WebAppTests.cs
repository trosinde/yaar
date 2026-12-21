using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Yaar.Application;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>The web application in memory with a data folder of its own per test.</summary>
public sealed class WebAppTests : IDisposable
{
    private readonly string _data = Path.Join(Path.GetTempPath(), "yaar-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly WebApplicationFactory<Program> _base = new();
    private readonly WebApplicationFactory<Program> _factory;

    public WebAppTests()
    {
        _factory = _base.WithWebHostBuilder(b => b.UseSetting(WebPaths.DataVariable, _data).UseSetting(UpdateCheck.SwitchVariable, "false"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _base.Dispose();
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // SQLite may still hold the file for a moment; the temp folder is cleaned by the system.
        }
    }

    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    [Fact]
    public async Task Update_check_against_a_fake_release_server_survives_a_restart()
    {
        using var server = new System.Net.HttpListener();
        var port = FreePort();
        server.Prefixes.Add($"http://127.0.0.1:{port}/");
        server.Start();
        var answering = Task.Run(async () =>
        {
            var context = await server.GetContextAsync();
            var body = """[{"tag_name":"v99.0.0-rc1","draft":false,"published_at":"2026-12-21T08:00:00Z","html_url":"https://example.local/r","assets":[{"name":"yaar-web-99.0.0-rc1-compose.yml"}]}]"""u8.ToArray();
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(body);
            context.Response.Close();
            return context.Request.Url!.PathAndQuery;
        }, TestContext.Current.CancellationToken);
        var repository = $"http://127.0.0.1:{port}/repos/trosinde/yaar";

        using (var first = _base.WithWebHostBuilder(b => b.UseSetting(WebPaths.DataVariable, _data).UseSetting(UpdateCheck.RepositoryVariable, repository)))
        {
            var notice = first.Services.GetRequiredService<UpdateNotice>();
            await notice.CheckAsync(TestContext.Current.CancellationToken);
            Assert.StartsWith("/repos/trosinde/yaar/releases", await answering, StringComparison.Ordinal);
            Assert.Equal("99.0.0-rc1", notice.Available?.Version);
        }

        using var restarted = _base.WithWebHostBuilder(b => b.UseSetting(WebPaths.DataVariable, _data).UseSetting(UpdateCheck.RepositoryVariable, repository));
        var again = restarted.Services.GetRequiredService<UpdateNotice>();
        Assert.Equal("99.0.0-rc1", again.Available?.Version);
        Assert.NotNull(again.State.Checked);
    }

    [Fact]
    public void Update_check_is_off_with_the_switch()
    {
        Assert.False(_factory.Services.GetRequiredService<UpdateNotice>().Enabled);
    }

    private static int FreePort()
    {
        using var socket = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    [Fact]
    public async Task Health_answers_without_sign_in()
    {
        using var client = Client();

        var answer = await client.GetStringAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("ok", answer);
    }

    [Fact]
    public async Task Without_users_every_page_leads_to_the_first_start()
    {
        using var client = Client();

        using var response = await client.GetAsync(new Uri("/admin/users", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/setup", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task First_start_page_asks_for_the_server_admin()
    {
        using var client = Client();

        var page = await client.GetStringAsync(new Uri("/setup", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("Create the first server admin", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Preview_of_a_comment_is_refused_without_a_session()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<AccountService>().CreateFirstServerAdminAsync("admin", "Admin", "Secret-Passw0rd");
            Assert.True(result.Ok, result.Error);
        }

        using var client = Client();
        using var form = new FormUrlEncodedContent([new KeyValuePair<string, string>("text", "- one\n- [x](https://dev.example.local)")]);
        using var response = await client.PostAsync(new Uri("/review/comment-preview", UriKind.Relative), form, TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("<li>", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task First_start_page_is_gone_once_a_user_exists()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<AccountService>().CreateFirstServerAdminAsync("admin", "Admin", "Secret-Passw0rd");
            Assert.True(result.Ok, result.Error);
        }

        using var client = Client();
        using var response = await client.GetAsync(new Uri("/setup", UriKind.Relative), TestContext.Current.CancellationToken);
        using var home = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
        Assert.StartsWith("/login", home.Headers.Location?.PathAndQuery ?? home.Headers.Location?.OriginalString ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public void One_time_passwords_are_strong_and_differ()
    {
        var a = AccountService.NewOneTimePassword();
        var b = AccountService.NewOneTimePassword();

        Assert.Equal(16, a.Length);
        Assert.NotEqual(a, b);
        Assert.Contains(a, char.IsDigit);
        Assert.DoesNotContain(a, c => "0O1lI".Contains(c, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Secrets_of_a_project_are_stored_encrypted()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var (project, error) = await store.CreateAsync("demo", "test");
        Assert.Null(error);

        await store.SaveAsync(project!, new ProjectSettingsInput { NewToken = "pat-secret-123", NewApiKey = "key-secret-456" }, "test");
        await store.SaveAsync(project!, new ProjectSettingsInput(), "test");

        Assert.NotNull(project!.ProtectedToken);
        Assert.DoesNotContain("pat-secret-123", project.ProtectedToken, StringComparison.Ordinal);
        Assert.DoesNotContain("key-secret-456", project.ProtectedApiKey ?? "", StringComparison.Ordinal);
        var box = scope.ServiceProvider.GetRequiredService<SecretBox>();
        Assert.Equal("pat-secret-123", box.Unprotect(project.ProtectedToken));
        Assert.Equal("key-secret-456", box.Unprotect(project.ProtectedApiKey));
        // SQLite keeps the file open; read it shared, as Windows refuses an exclusive read.
        await using var file = new FileStream(Path.Join(_data, "yaar.db"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file, System.Text.Encoding.UTF8);
        var raw = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("pat-secret-123", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("key-secret-456", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_an_api_key_the_server_queues_no_review_and_no_measurement()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var jobs = _factory.Services.GetRequiredService<ReviewJobs>();
        var (project, _) = await store.CreateAsync("demo", "test");
        await store.SaveAsync(project!, new ProjectSettingsInput { ModelEndpoint = "https://llm.example.local/v1" }, "test");

        Assert.False(project!.HasModelAccess);
        Assert.Throws<InvalidOperationException>(() => jobs.Enqueue(project, "https://dev.example.local/tfs/Coll/Demo/_git/app", 42, "Add order worker", ReviewTrigger.Hand, "test"));
        Assert.Throws<InvalidOperationException>(() => jobs.EnqueueGym(project, "DEMO-001", "test"));
        Assert.Empty(jobs.All);

        await store.SaveAsync(project, new ProjectSettingsInput { ModelEndpoint = "https://llm.example.local/v1", NewApiKey = "synthetic-test-key" }, "test");
        Assert.True(project.HasModelAccess);
    }

    /// <summary>A queue of its own that is not started: every job stays where the test puts it.</summary>
    private ReviewJobs Jobs() => new(_factory.Services.GetRequiredService<IServiceScopeFactory>(),
        _factory.Services.GetRequiredService<WorkspaceFactory>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ReviewJobs>.Instance);

    private static async Task<Yaar.Web.Data.WebProject> ProjectAsync(IServiceScope scope, string name)
    {
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var (project, _) = await store.CreateAsync(name, "test");
        await store.SaveAsync(project!, new ProjectSettingsInput { ModelEndpoint = "https://llm.example.local/v1", NewApiKey = "synthetic-test-key" }, "test");
        return project!;
    }

    [Fact]
    public async Task One_job_per_project_runs_and_a_busy_project_stops_no_other()
    {
        using var scope = _factory.Services.CreateScope();
        using var jobs = Jobs();
        var first = await ProjectAsync(scope, "first");
        var second = await ProjectAsync(scope, "second");
        jobs.EnqueueGym(first, "DEMO-001", "test");
        jobs.EnqueueGym(first, "DEMO-002", "test");
        jobs.EnqueueGym(second, "DEMO-001", "test");

        Assert.Equal("first", jobs.Next()!.Project);
        Assert.Equal("second", jobs.Next()!.Project);
        Assert.Null(jobs.Next());
    }

    [Fact]
    public async Task After_a_restart_waiting_jobs_wait_again_and_the_interrupted_one_is_named()
    {
        using var scope = _factory.Services.CreateScope();
        var project = await ProjectAsync(scope, "demo");
        var db = scope.ServiceProvider.GetRequiredService<Yaar.Web.Data.WebDb>();
        using (var before = Jobs())
        {
            before.EnqueueGym(project, "DEMO-001", "test");
            before.EnqueueGym(project, "DEMO-002", "test");
            var stopped = before.EnqueueGym(project, "DEMO-003", "test");
            before.Stop(stopped.Id, "test");
        }

        db.StoredJobs.OrderBy(j => j.Id).First().Running = true; // killed in the middle of the first
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        using var after = Jobs();
        after.Restore();

        Assert.Equal(new[] { "waiting", "failed" }, after.All.Select(j => j.State));
        Assert.Equal("The server stopped in the middle of this job. Start it again.", after.All[1].Error);
        Assert.Equal("DEMO-002", after.Next()!.RuleId);
    }

    [Fact]
    public async Task A_job_that_waits_is_stopped_once_and_the_pull_request_can_be_started_again()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var (project, _) = await store.CreateAsync("demo", "test");
        await store.SaveAsync(project!, new ProjectSettingsInput { ModelEndpoint = "https://llm.example.local/v1", NewApiKey = "synthetic-test-key" }, "test");
        using var jobs = Jobs();
        var first = jobs.Enqueue(project!, "https://dev.example.local/tfs/Coll/Demo/_git/app", 42, "Add order worker", ReviewTrigger.Hand, "test");

        Assert.True(jobs.Stop(first.Id, "admin"));
        Assert.False(jobs.Stop(first.Id, "admin"));

        Assert.Equal("stopped", first.State);
        Assert.Equal("stopped by admin", first.Step);
        Assert.NotSame(first, jobs.Enqueue(project!, "https://dev.example.local/tfs/Coll/Demo/_git/app", 42, "Add order worker", ReviewTrigger.Hand, "test"));
    }

    /// <summary>A database context serves one thread. The review pages work on others while the frame of the page uses the context of the
    /// request, so their service must not even get it.</summary>
    [Fact]
    public void The_review_pages_never_share_the_database_context_of_the_request()
    {
        var needs = typeof(ReviewBoard).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();

        Assert.DoesNotContain(typeof(Yaar.Web.Data.WebDb), needs);
        using var scope = _factory.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReviewBoard>());
    }

    [Fact]
    public async Task A_deleted_project_leaves_no_files_for_the_next_one_of_the_same_name()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var folder = scope.ServiceProvider.GetRequiredService<WebPaths>().ProjectFolder("demo");
        var (project, _) = await store.CreateAsync("demo", "test");
        Directory.CreateDirectory(Path.Join(folder, "reviews"));
        await File.WriteAllTextAsync(Path.Join(folder, "reviews", "old.json"), "{}", TestContext.Current.CancellationToken);

        await store.DeleteAsync(project!, "test");

        Assert.False(Directory.Exists(folder));
        var (again, error) = await store.CreateAsync("demo", "test");
        Assert.NotNull(again);
        Assert.Null(error);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task Webhook_without_an_api_key_answers_success_and_queues_nothing()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();
        var box = scope.ServiceProvider.GetRequiredService<SecretBox>();
        Assert.True((await scope.ServiceProvider.GetRequiredService<AccountService>().CreateFirstServerAdminAsync("admin", "Admin", "Secret-Passw0rd")).Ok);
        var db = scope.ServiceProvider.GetRequiredService<Yaar.Web.Data.WebDb>();
        var (project, _) = await store.CreateAsync("demo", "test");
        await store.SaveAsync(project!, new ProjectSettingsInput { CodeRepositories = "https://dev.example.local/tfs/Coll/Demo/_git/app" }, "test");
        project!.WebhookActive = true;
        project.ProtectedWebhookSecret = box.Protect("synthetic-secret");
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        using var client = Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/hooks/demo", UriKind.Relative))
        {
            Content = new StringContent("""{"eventType":"git.pullrequest.created","resource":{"pullRequestId":42,"status":"active","repository":{"name":"app","remoteUrl":"https://dev.example.local/tfs/Coll/Demo/_git/app"}}}"""),
        };
        request.Headers.Add(WebhookReceiver.SecretHeader, "synthetic-secret");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no model access", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Empty(_factory.Services.GetRequiredService<ReviewJobs>().All);
    }

    [Fact]
    public async Task Project_names_are_checked()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ProjectStore>();

        Assert.NotNull((await store.CreateAsync("Not Valid", "test")).Error);
        Assert.Null((await store.CreateAsync("demo-1", "test")).Error);
        Assert.NotNull((await store.CreateAsync("demo-1", "test")).Error);
    }
}
