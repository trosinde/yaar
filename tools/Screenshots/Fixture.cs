using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Manager.Core;
using Yaar.Manager.Platform;

namespace Yaar.Screenshots;

/// <summary>
/// A complete manager on a temporary folder with synthetic data only: the project "demo" on a git copy of the demo
/// rules, a local code repository with active and completed pull requests by "Max Muster", "Erika Muster" and
/// "Jonas Beispiel", an in-memory Azure DevOps (<see cref="DemoAzure"/>) and in-memory models (<see cref="DemoModels"/>).
/// Nothing reaches the network.
/// </summary>
public sealed class Fixture : IDisposable
{
    public const string CodeRepository = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";

    /// <summary>Placeholder folder that replaces the temporary folder in rendered texts.</summary>
    public const string DisplayRoot = @"C:\Users\max.muster\YAAR";

    private readonly Dictionary<string, string?> _variables = [];

    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    private Fixture(string root) => Root = root;

    /// <summary>The temporary folder; shown as <see cref="DisplayRoot"/> in the pictures.</summary>
    public string Root { get; }

    public ManagerContext Context { get; private set; } = null!;

    public string Rules { get; private set; } = "";

    public QuietShell Shell { get; } = new();

    /// <summary>The key of this computer is gone: the manager without model access.</summary>
    public void RemoveKey() => _variables.Remove("YAAR_API_KEY");

    /// <summary>An encrypted settings file of a second synthetic computer: another endpoint, "demo" and a new project.</summary>
    public string SettingsFileOfAnotherComputer(string password)
    {
        var other = Path.Join(Root, "other");
        Directory.CreateDirectory(other);
        var (projects, models) = (Path.Join(other, "projects.json"), Path.Join(other, "models.json"));
        ProjectSettings.Save(projects, new Project("demo", CodeRepository, Rules, "main", null, null));
        ProjectSettings.Save(projects, new Project("shop", CodeRepository.Replace("/app", "/shop", StringComparison.Ordinal), Rules, "main", null, null));
        SetupService.SetEndpoint(models, "https://llm-new.example.local/v1");
        var file = Path.Join(other, "yaar-demo.yaar-settings");
        new SettingsTransferService(new YaarEnvironment(name => name switch
        {
            ProjectSettings.EnvironmentVariable => projects,
            "YAAR_MODELS" => models,
            "YAAR_API_KEY" => "synthetic-other-key",
            _ => null,
        })).Export(file, new SettingsExportOptions(password, IncludeApiKey: true));
        return file;
    }

    public static Fixture Create(Dispatcher dispatcher)
    {
        var fx = new Fixture(Path.Join(Path.GetTempPath(), "yaar-screenshots", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)));
        Directory.CreateDirectory(fx.Root);
        var v = fx._variables;
        v[ProjectSettings.EnvironmentVariable] = Path.Join(fx.Root, "projects.json");
        v["YAAR_MODELS"] = Path.Join(fx.Root, "models.json");
        v["YAAR_CACHE"] = Path.Join(fx.Root, "cache");
        v[DiagnosticLog.EnvironmentVariable] = Path.Join(fx.Root, "logs");
        v["YAAR_GYM_RUNS"] = Path.Join(fx.Root, "gym-runs");
        v["YAAR_REVIEWS"] = Path.Join(fx.Root, "reviews");
        v["YAAR_STATS"] = Path.Join(fx.Root, "stats");
        v["YAAR_API_KEY"] = "synthetic-screenshot-key";
        SetupService.SetEndpoint(v["YAAR_MODELS"]!, "https://llm.example.local/v1");
        AddPrices(v["YAAR_MODELS"]!);

        fx.Rules = fx.DemoRules();
        var azure = fx.CodeRepositoryWithPullRequests();
        ProjectSettings.Save(v[ProjectSettings.EnvironmentVariable]!, new Project("demo", CodeRepository, fx.Rules, "main", null, null));
        new ManagerSettings(LastProject: "demo", CoverageGroups: new Dictionary<string, string> { ["demo"] = "Demo Architects" }, OpenCodeVariables: ["HTTPS_PROXY"])
            .Save(Path.Join(fx.Root, ManagerSettings.FileName));

        var environment = new YaarEnvironment(name => v.GetValueOrDefault(name), new MemoryKeyStore(), new Routing(new DemoModels(), azure));
        var skills = Path.Join(fx.Root, "skills");
        foreach (var skill in new[] { "yaar-review", "yaar-gym", "yaar-rules", "yaar-wiki" })
        {
            Directory.CreateDirectory(Path.Join(skills, skill));
            File.WriteAllText(Path.Join(skills, skill, "SKILL.md"), "synthetic\n");
        }

        var assistant = new AssistantService(() => ["OpenCode Desktop"], name => v.GetValueOrDefault(name), skills);
        fx.Context = new ManagerContext(environment, fx.Shell, new WpfDispatcher(dispatcher), assistant)
        {
            UserVariables = new UserVariables(name => name == "HTTPS_PROXY" ? "http://proxy.example.local:8080" : null, (_, _) => { }),
        };
        return fx;
    }

    public void Dispose()
    {
        for (var attempt = 0; attempt < 20 && Directory.Exists(Root); attempt++)
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(Root, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>Prices per million tokens, so the gym starts with the cheapest model and costs are shown.</summary>
    private static void AddPrices(string file)
    {
        var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        var prices = new JsonObject();
        foreach (var (model, input, output) in new[] { ("model-a", 0.10, 0.40), ("model-b", 0.40, 1.60), ("gpt-4.1-mini", 0.80, 3.20), ("gpt-4.1", 2.00, 8.00) })
        {
            prices[model] = new JsonObject { ["inputPerMillion"] = input, ["outputPerMillion"] = output };
        }

        json["prices"] = prices;
        File.WriteAllText(file, json.ToJsonString(_indented));
    }

    /// <summary>A git copy of the demo rules on <c>main</c>, so releases can commit.</summary>
    private string DemoRules()
    {
        var source = Path.Join(RepositoryRoot(), "demo");
        var target = Path.Join(Root, "rules");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Join(target, relative))!);
            File.Copy(file, Path.Join(target, relative));
        }

        // DEMO-003 is released here, so the quality report (released rules only) has more than one rule.
        var dispose = Path.Join(target, "rules", "resources", "dispose-fields.md");
        File.WriteAllText(dispose, File.ReadAllText(dispose).Replace("status: observe", "status: released", StringComparison.Ordinal));
        Git(target, "init", "-b", "main");
        Identity(target);
        Git(target, "add", "-A");
        Git(target, "commit", "-m", "Demo rules");
        return target;
    }

    /// <summary>The code repository "app": a base on <c>main</c> and one branch per pull request.</summary>
    private DemoAzure CodeRepositoryWithPullRequests()
    {
        var source = Path.Join(Root, "app");
        Directory.CreateDirectory(source);
        Git(source, "init", "-b", "main");
        Identity(source);
        Write(source, "README.md", "# Demo shop\n");
        Write(source, "src/Shop/Order.cs", "namespace Shop;\n\npublic sealed record Order(int Id, decimal Total);\n");
        Git(source, "add", "-A");
        Git(source, "commit", "-m", "Base");
        var target = Output(source, "rev-parse", "HEAD");
        var cloneUrl = new Uri(source).AbsoluteUri;
        var now = DateTimeOffset.UtcNow;
        var azure = new DemoAzure();

        string Branch(string name, string file, string content)
        {
            Git(source, "checkout", "-q", "-b", name, target);
            Write(source, file, content);
            Git(source, "add", "-A");
            Git(source, "commit", "-m", name);
            var commit = Output(source, "rev-parse", "HEAD");
            Git(source, "checkout", "-q", "main");
            return commit;
        }

        void Active(int id, string title, string author, string branch, string file, string content, int daysAgo) =>
            azure.Active.Add(new DemoPullRequest(id, title, author, branch, Branch(branch, file, content), target, cloneUrl, now.AddDays(-daysAgo), null, []));

        void Completed(int id, string title, string author, string branch, string file, string content, int daysAgo, params (string Name, int Vote)[] votes) =>
            azure.Completed.Add(new DemoPullRequest(id, title, author, branch, Branch(branch, file, content), target, cloneUrl,
                now.AddDays(-daysAgo - 2), now.AddDays(-daysAgo), votes));

        Active(42, "Add order worker", "Max Muster", "feature/order-worker", "src/Shop/OrderWorker.cs", Code.SilentCatch, 2);
        Active(43, "Export invoices as CSV", "Erika Muster", "feature/invoice-export", "src/Shop/InvoiceExport.cs", Code.UndisposedField, 1);
        Active(44, "Retry failed shipments", "Jonas Beispiel", "feature/shipment-retry", "src/Shop/ShipmentRetry.cs", Code.LoggedCatch, 1);
        Active(45, "Describe the setup in the README", "Max Muster", "docs/setup", "docs/setup.md", "# Setup\n\nRun the shop locally.\n", 0);

        Completed(31, "Customer lookup cache", "Erika Muster", "feature/customer-cache", "src/Shop/CustomerCache.cs", Code.BadName, 70,
            ("Demo Architects", 10), ("Max Muster", 10));
        Completed(32, "Payment provider timeout", "Jonas Beispiel", "fix/payment-timeout", "src/Shop/PaymentClient.cs", Code.SilentCatch2, 55,
            ("Demo Architects", 0));
        Completed(33, "Order history page", "Max Muster", "feature/order-history", "src/Shop/OrderHistory.cs", Code.Clean("OrderHistory"), 48,
            ("Demo Architects", 10), ("Erika Muster", 5));
        Completed(34, "Nightly report stream", "Erika Muster", "feature/nightly-report", "src/Shop/NightlyReport.cs", Code.UndisposedField2, 34);
        Completed(35, "Discount rules", "Jonas Beispiel", "feature/discounts", "src/Shop/Discounts.cs", Code.Clean("Discounts"), 20,
            ("Demo Architects", 10));
        Completed(36, "Stock sync", "Max Muster", "feature/stock-sync", "src/Shop/StockSync.cs", Code.SilentCatch3, 9);
        Completed(37, "Invoice numbers", "Erika Muster", "feature/invoice-numbers", "src/Shop/InvoiceNumbers.cs", Code.Clean("InvoiceNumbers"), 4,
            ("Demo Architects", 10), ("Jonas Beispiel", 10));
        return azure;
    }

    /// <summary>The release commits in the rule folder with the user's git identity; the runner has none.</summary>
    private static void Identity(string folder)
    {
        Git(folder, "config", "user.name", "Max Muster");
        Git(folder, "config", "user.email", "max.muster@example.local");
        Git(folder, "config", "commit.gpgsign", "false");
    }

    private static void Write(string folder, string relative, string content)
    {
        var file = Path.Join(folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    private static void Git(string folder, params string[] args)
    {
        var (code, _, error) = RunGit(folder, args);
        if (code != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {error}");
        }
    }

    private static string Output(string folder, params string[] args) => RunGit(folder, args).Output.Trim();

    private static (int Code, string Output, string Error) RunGit(string folder, string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var setting in new[] { "user.email=max.muster@example.local", "user.name=Max Muster", "commit.gpgsign=false", "core.autocrlf=false" })
        {
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add(setting);
        }

        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("git did not start");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error);
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the tool.");
    }
}

/// <summary>The code of the pull requests: each file shows one rule's problem, or none.</summary>
internal static class Code
{
    public const string SilentCatch = """
        namespace Shop;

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

        """;

    public const string SilentCatch2 = """
        namespace Shop;

        public sealed class PaymentClient(IPaymentApi api)
        {
            public bool TryCharge(Order order)
            {
                try
                {
                    api.Charge(order.Id, order.Total);
                    return true;
                }
                catch (TimeoutException)
                {
                    // ignored
                }

                return false;
            }
        }

        """;

    public const string SilentCatch3 = """
        namespace Shop;

        public sealed class StockSync(IStockApi api)
        {
            public void Run()
            {
                try
                {
                    api.Sync();
                }
                catch (HttpRequestException)
                {
                    // ignored
                }
            }
        }

        """;

    public const string LoggedCatch = """
        namespace Shop;

        public sealed class ShipmentRetry(IShipments shipments, ILogger<ShipmentRetry> log)
        {
            public void RetryFailed()
            {
                foreach (var shipment in shipments.Failed())
                {
                    try
                    {
                        shipments.Send(shipment);
                    }
                    catch (HttpRequestException ex)
                    {
                        log.LogWarning(ex, "Shipment {Id} failed again", shipment.Id);
                    }
                }
            }
        }

        """;

    public const string UndisposedField = """
        namespace Shop;

        public sealed class InvoiceExport
        {
            private readonly FileStream _file = File.Create("invoices.csv");

            public void Write(Invoice invoice)
            {
                var cust_name = invoice.Customer.Trim();
                var line = Encoding.UTF8.GetBytes($"{invoice.Id};{cust_name};{invoice.Total}\n");
                _file.Write(line);
            }
        }

        """;

    public const string UndisposedField2 = """
        namespace Shop;

        public sealed class NightlyReport
        {
            private readonly FileStream _report = File.Create("nightly.txt");

            public void Add(string line) => _report.Write(Encoding.UTF8.GetBytes(line + "\n"));
        }

        """;

    public const string BadName = """
        namespace Shop;

        public sealed class CustomerCache(ICustomers customers)
        {
            private readonly Dictionary<int, Customer> cust_cache = [];

            public Customer Get(int id) => cust_cache.TryGetValue(id, out var c) ? c : cust_cache[id] = customers.Load(id);
        }

        """;

    public static string Clean(string name) => $$"""
        namespace Shop;

        /// <summary>{{name}} of the demo shop.</summary>
        public sealed class {{name}}
        {
            /// <summary>Number of entries.</summary>
            public int Count { get; private set; }
        }

        """;
}

/// <summary>A pull request of the in-memory Azure DevOps.</summary>
public sealed record DemoPullRequest(
    int Id, string Title, string Author, string Branch, string SourceCommit, string TargetCommit, string CloneUrl,
    DateTimeOffset Created, DateTimeOffset? Closed, IReadOnlyList<(string Name, int Vote)> Votes)
{
    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["pullRequestId"] = Id,
            ["title"] = Title,
            ["createdBy"] = new JsonObject { ["displayName"] = Author },
            ["sourceRefName"] = "refs/heads/" + Branch,
            ["targetRefName"] = "refs/heads/main",
            ["status"] = Closed is null ? "active" : "completed",
            ["lastMergeSourceCommit"] = new JsonObject { ["commitId"] = SourceCommit },
            ["lastMergeTargetCommit"] = new JsonObject { ["commitId"] = TargetCommit },
            ["creationDate"] = Created.ToString("o", CultureInfo.InvariantCulture),
            ["repository"] = new JsonObject { ["remoteUrl"] = CloneUrl },
        };
        if (Closed is { } closed)
        {
            json["closedDate"] = closed.ToString("o", CultureInfo.InvariantCulture);
            var reviewers = new JsonArray();
            foreach (var (name, vote) in Votes)
            {
                var group = name == "Demo Architects";
                reviewers.Add(new JsonObject
                {
                    ["displayName"] = name,
                    ["vote"] = vote,
                    ["isContainer"] = group,
                    ["votedFor"] = group ? new JsonArray() : new JsonArray(new JsonObject { ["displayName"] = "Demo Architects" }),
                });
            }

            json["reviewers"] = reviewers;
        }

        return json;
    }
}

/// <summary>In-memory Azure DevOps for the repository "app": active and completed pull requests, threads; records
/// posted threads. No network.</summary>
public sealed class DemoAzure : HttpMessageHandler
{
    private readonly Dictionary<int, List<string>> _threads = [];

    public List<DemoPullRequest> Active { get; } = [];

    public List<DemoPullRequest> Completed { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var path = uri.AbsolutePath;
        var query = Uri.UnescapeDataString(uri.Query);
        string json;
        if (path.EndsWith("/threads", StringComparison.OrdinalIgnoreCase))
        {
            var id = int.Parse(path.Split('/')[^2], CultureInfo.InvariantCulture);
            lock (_threads)
            {
                var list = _threads.TryGetValue(id, out var l) ? l : _threads[id] = [];
                if (request.Method == HttpMethod.Post)
                {
                    list.Add(request.Content is null ? "{}" : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult());
                    json = string.Create(CultureInfo.InvariantCulture, $$"""{"id":{{list.Count}}}""");
                }
                else
                {
                    // Posted threads come back with an id and a state: fixed, active or won't fix in turn.
                    var threads = list.Select((body, i) => Thread(body, i + 1));
                    json = new JsonObject { ["value"] = new JsonArray([.. threads]) }.ToJsonString();
                }
            }
        }
        else if (path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase))
        {
            var completed = query.Contains("status=completed", StringComparison.OrdinalIgnoreCase);
            var skip = query.Contains("$skip=", StringComparison.Ordinal) && !query.Contains("$skip=0", StringComparison.Ordinal);
            var list = skip ? [] : completed ? Completed : Active;
            json = new JsonObject { ["value"] = new JsonArray([.. list.Select(p => (JsonNode)p.ToJson())]) }.ToJsonString();
        }
        else if (path.Contains("/pullrequests/", StringComparison.OrdinalIgnoreCase))
        {
            var id = int.Parse(path.Split('/')[^1], CultureInfo.InvariantCulture);
            json = (Active.Concat(Completed).FirstOrDefault(p => p.Id == id) ?? Active[0]).ToJson().ToJsonString();
        }
        else if (path.EndsWith("/refs", StringComparison.OrdinalIgnoreCase))
        {
            json = """{"value":[{"name":"refs/heads/main"},{"name":"refs/heads/develop"}]}""";
        }
        else
        {
            json = """{"id":"r1","name":"app","defaultBranch":"refs/heads/main"}""";
        }

        await Task.Yield();
        return Json(json);
    }

    private static JsonObject Thread(string body, int id)
    {
        var thread = JsonNode.Parse(body)!.AsObject();
        thread["id"] = id;
        thread["status"] = id % 3 == 0 ? "wontFix" : id % 2 == 0 ? "active" : "fixed";
        return thread;
    }

    /// <summary>The response goes to the caller, which disposes it.</summary>
    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

/// <summary>In-memory models: "model-a" misses the problem in two of five runs, every other model finds what the
/// rule asks for. The rule comes from the system prompt, the problem from a marker in the code; the finding quotes the line with
/// <c>Place</c>, and "{0}" in its texts is the type in the brackets of that line.</summary>
public sealed class DemoModels : HttpMessageHandler
{
    private readonly Dictionary<string, int> _calls = [];

    private static readonly (string Rule, string Marker, string Place, string Message, string Fix)[] _problems =
    [
        ("No silent catch", "// ignored", "catch (", "The catch block ignores the {0}; nobody notices that the work failed.", "Log the {0}, or remove the catch block."),
        ("Dispose disposable fields", "private readonly FileStream", "private readonly FileStream", "The FileStream in this field is never disposed, so its file stays open and locked.", "Implement IDisposable and dispose the FileStream in Dispose()."),
        ("naming guideline", "cust_", "cust_", "The name abbreviates Customer as cust_ and has an underscore.", "Write the name in camelCase and in full, for example customerName."),
    ];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Get)
        {
            var list = JsonSerializer.Serialize(new { data = new[] { new { id = "model-a" }, new { id = "model-b" }, new { id = "gpt-4.1-mini" }, new { id = "gpt-4.1" } } });
            return Text(list);
        }

        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var model = body["model"]?.GetValue<string>() ?? "";
        var system = body["messages"]![0]!["content"]!.GetValue<string>();
        var user = body["messages"]![1]!["content"]!.GetValue<string>();
        // Calls are counted per model and case, so "model-a" misses the same runs every time.
        var key = model + "\n" + user;
        int call;
        int delay;
        lock (_calls)
        {
            call = _calls[key] = _calls.GetValueOrDefault(key) + 1;
            delay = 200 + ((call * 137) + (user.Length % 97 * 31)) % 500;
        }

        var findings = new JsonArray();
        foreach (var (rule, marker, place, message, fix) in _problems)
        {
            if (!system.Contains(rule, StringComparison.OrdinalIgnoreCase) || !user.Contains(marker, StringComparison.Ordinal))
            {
                continue;
            }

            if (model == "model-a" && call % 5 is 2 or 4)
            {
                continue;
            }

            var (file, line, code) = Locate(user, place);
            var type = code.Split('(', ')') is [_, var inner, ..] ? inner.Split(' ')[0] : "";
            findings.Add(new JsonObject { ["file"] = file, ["line"] = line, ["code"] = code, ["message"] = message.Replace("{0}", type, StringComparison.Ordinal),
                ["fix"] = fix.Replace("{0}", type, StringComparison.Ordinal) });
        }

        var content = new JsonObject { ["findings"] = findings }.ToJsonString();
        var answer = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content } } },
            usage = new { prompt_tokens = 1800, completion_tokens = 120 },
        });
        await Task.Delay(delay, cancellationToken);
        return Text(answer);
    }

    /// <summary>File and new line number of the first line with <paramref name="marker"/> in a unified diff; the demo
    /// worker when the text is no diff (gym cases).</summary>
    private static (string File, int Line, string Code) Locate(string user, string marker)
    {
        string? file = null;
        var line = 0;
        foreach (var raw in user.Split('\n'))
        {
            if (raw.StartsWith("+++ ", StringComparison.Ordinal))
            {
                file = raw[4..].Trim();
                file = file.StartsWith("b/", StringComparison.Ordinal) ? file[2..] : file;
            }
            else if (raw.StartsWith("@@", StringComparison.Ordinal))
            {
                var plus = raw.IndexOf('+', StringComparison.Ordinal);
                var end = raw.IndexOfAny([',', ' '], plus);
                line = int.Parse(raw[(plus + 1)..end], CultureInfo.InvariantCulture) - 1;
            }
            else if (file is not null && !raw.StartsWith('-'))
            {
                line++;
                if (raw.Contains(marker, StringComparison.Ordinal))
                {
                    return (file, line, raw[1..].Trim());
                }
            }
        }

        return ("src/Demo/OrderWorker.cs", 11, "catch (InvalidOperationException)");
    }

    /// <summary>The response goes to the caller, which disposes it.</summary>
    private static HttpResponseMessage Text(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };
}

/// <summary>Model calls (host llm.example.local) to the models, everything else to Azure DevOps.</summary>
public sealed class Routing(HttpMessageHandler models, HttpMessageHandler azure) : HttpMessageHandler
{
    private readonly HttpMessageInvoker _models = new(models, disposeHandler: false);
    private readonly HttpMessageInvoker _azure = new(azure, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        request.RequestUri!.Host == "llm.example.local" ? _models.SendAsync(request, cancellationToken) : _azure.SendAsync(request, cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _models.Dispose();
            _azure.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Opens and copies nothing; answers every question with yes.</summary>
public sealed class QuietShell : IShell
{
    public void OpenUrl(string url)
    {
    }

    public void CopyText(string text)
    {
    }

    public bool Confirm(string question) => true;

    public void Start(string program, IReadOnlyList<string> arguments, string workingDirectory)
    {
    }

    public string? ChooseFileToSave(string suggestedName, TransferFileKind kind = TransferFileKind.Settings) => null;

    /// <summary>The file the dialog "Open" answers with.</summary>
    public string? FileToOpen { get; set; }

    public string? ChooseFileToOpen(TransferFileKind kind = TransferFileKind.Settings) => FileToOpen;

    public string? ChooseFolder(string title) => null;
}

/// <summary>Key store in memory.</summary>
public sealed class MemoryKeyStore : IKeyStore
{
    private readonly Dictionary<string, string> _keys = [];

    public string? Read(string target) => _keys.GetValueOrDefault(target);

    public void Write(string target, string secret) => _keys[target] = secret;

    public bool Delete(string target) => _keys.Remove(target);
}

/// <summary>"Start with Windows" without the registry.</summary>
public sealed class NoAutostart : IAutostart
{
    public bool IsEnabled { get; private set; } = true;

    public void SetEnabled(bool enabled) => IsEnabled = enabled;
}
