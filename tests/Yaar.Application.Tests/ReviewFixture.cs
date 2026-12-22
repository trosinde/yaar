using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Cache;

namespace Yaar.Application.Tests;

/// <summary>A code repository with one pull request (a swallowed exception), a copy of the demo rules, a fake Azure
/// DevOps and a fake model endpoint that finds the swallowed exception. Synthetic data only, no network.</summary>
internal sealed class ReviewFixture : IDisposable
{
    public const string Repo = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app";

    private readonly GitRunner _git = new();

    public ReviewFixture()
    {
        Directory.CreateDirectory(Root);
        Rules = Path.Join(Root, "rules");
        var demo = Path.Join(RepositoryRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Join(Rules, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        var source = Path.Join(Root, "source");
        Directory.CreateDirectory(Path.Join(source, "src", "Demo"));
        _git.Check(source, "init", "--quiet", "-b", "main");
        _git.Check(source, "config", "user.name", "YAAR Test");
        _git.Check(source, "config", "user.email", "test@example.local");
        _git.Check(source, "config", "commit.gpgsign", "false");
        File.WriteAllText(Path.Join(source, "README.md"), "demo\n");
        _git.Check(source, "add", "--all");
        _git.Check(source, "commit", "--quiet", "-m", "base");
        var target = _git.Check(source, "rev-parse", "HEAD");
        _git.Check(source, "checkout", "--quiet", "-b", "feature");
        File.WriteAllText(Path.Join(source, "src", "Demo", "OrderWorker.cs"),
            "namespace Demo;\n\npublic sealed class OrderWorker(IOrderQueue queue)\n{\n    public void ProcessNext()\n    {\n        try\n        {\n            queue.Dequeue().Process();\n        }\n        catch (InvalidOperationException)\n        {\n            // ignored\n        }\n    }\n}\n");
        _git.Check(source, "add", "--all");
        _git.Check(source, "commit", "--quiet", "-m", "worker");
        Azure = new FakeAzure(new Uri(source).AbsoluteUri, _git.Check(source, "rev-parse", "HEAD"), target);
        Models = Path.Join(Root, "models.json");
        SetupService.SetEndpoint(Models, "https://llm.example.local");
        Variables = new Dictionary<string, string?>
        {
            ["YAAR_MODELS"] = Models,
            ["YAAR_API_KEY"] = "synthetic-test-key",
            ["YAAR_CACHE"] = Path.Join(Root, "cache"),
            ["YAAR_REVIEWS"] = Path.Join(Root, "reviews"),
            ["YAAR_STATS"] = Path.Join(Root, "stats"),
        };
    }

    public string Root { get; } = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public string Rules { get; }

    public string Models { get; }

    public FakeAzure Azure { get; }

    public Dictionary<string, string?> Variables { get; }

    public Project Project => new("demo", Repo, Rules, "main", null, null);

    public YaarEnvironment Environment() => new(Variables.GetValueOrDefault, null, new Routing(Azure));

    /// <summary>A second computer: its own reviews, cache and statistics folders, the same Azure DevOps and models
    /// (change add-shared-triage).</summary>
    public YaarEnvironment OtherComputer()
    {
        var variables = new Dictionary<string, string?>(Variables)
        {
            ["YAAR_CACHE"] = Path.Join(Root, "other", "cache"),
            ["YAAR_REVIEWS"] = Path.Join(Root, "other", "reviews"),
            ["YAAR_STATS"] = Path.Join(Root, "other", "stats"),
        };
        return new(variables.GetValueOrDefault, null, new Routing(Azure));
    }

    /// <summary>Turns the rule folder into a clone of a new local bare repository (rule branch <c>main</c>) and returns
    /// the bare repository; its <c>origin</c> is a file URI, as the statistics need a URL (change add-direct-push).</summary>
    public string RulesWithRemote()
    {
        var bare = Path.Join(Root, "rules.git");
        _git.Check(null, "init", "--quiet", "--bare", "-b", "main", bare);
        _git.Check(Rules, "init", "--quiet", "-b", "main");
        _git.Check(Rules, "config", "user.name", "YAAR Test");
        _git.Check(Rules, "config", "user.email", "test@example.local");
        _git.Check(Rules, "config", "commit.gpgsign", "false");
        _git.Check(Rules, "add", "--all");
        _git.Check(Rules, "commit", "--quiet", "-m", "rules");
        _git.Check(Rules, "remote", "add", "origin", new Uri(bare).AbsoluteUri);
        _git.Check(Rules, "push", "--quiet", "origin", "HEAD:refs/heads/main");
        return bare;
    }

    public static ReviewSelection DemoRule => new(RuleId: "DEMO-001");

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
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 50)
            {
                Thread.Sleep(100);
            }
        }
    }

    public static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }

    /// <summary>Fake Azure DevOps: one active pull request 42, records requests.</summary>
    internal sealed class FakeAzure(string cloneUrl, string sourceCommit, string targetCommit) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path)> Requests { get; } = [];

        public string SourceCommit { get; set; } = sourceCommit;

        /// <summary>Another answer of the model for a system prompt (change rerun-missing-rules); null: the usual one.</summary>
        public Func<string, string?>? ModelAnswer { get; set; }

        /// <summary>The answer of the model to the question which findings have one cause, given the findings (change add-finding-groups);
        /// null: none belong together.</summary>
        public Func<string, string?>? GroupAnswer { get; set; }

        /// <summary>The ids of the rules the model was asked for, one per call.</summary>
        public System.Collections.Concurrent.ConcurrentQueue<string> Asked { get; } = new();

        /// <summary>Also list pull request 43 (same commits, author "Other Author").</summary>
        public bool Second { get; set; }

        /// <summary>Also list completed pull requests 40 (no review vote) and 41 (approved by "[Demo]\Architecture").</summary>
        public bool Completed { get; set; }

        /// <summary>The person Azure DevOps names as signed in (change add-shared-triage); null: none.</summary>
        public string? User { get; set; }

        /// <summary>A YAAR comment of "Carla Reviewer" for DEMO-001 at src/Demo/OrderWorker.cs line 12 (change add-shared-triage).</summary>
        public bool YaarComment { get; set; }

        /// <summary>Azure DevOps does not answer about the comment threads (change unify-finding-decisions).</summary>
        public bool ThreadsFail { get; set; }

        /// <summary>With a list, comments that are posted stay on the pull request and can be closed (change add-finding-groups).</summary>
        public List<JsonObject>? Comments { get; set; }

        /// <summary>The YAAR comment was withdrawn: its thread was closed with a PATCH.</summary>
        public bool YaarCommentClosed { get; private set; }

        private string YaarThreads => YaarCommentClosed ? YaarThreadsOpen.Replace("\"status\":\"active\"", "\"status\":\"closed\"", StringComparison.Ordinal) : YaarThreadsOpen;

        private const string YaarThreadsOpen = """
            {"value":[
              {"id":21,"status":"active","threadContext":{"filePath":"/src/Demo/OrderWorker.cs","rightFileStart":{"line":12}},"comments":[{"content":"🔴 **[critical | L1] DEMO-001 Swallowed exception**\n\nException is swallowed.\n\n_YAAR · rule DEMO-001_","commentType":"text","publishedDate":"2026-12-20T08:00:00Z","author":{"displayName":"Carla Reviewer","uniqueName":"carla@example.local"}}]}
            ]}
            """;

        /// <summary>Threads with invented authors for rule discovery: two reviewers (English and German), the author, a bot,
        /// a short remark and a YAAR comment (change add-rule-discovery).</summary>
        public bool ReviewThreads { get; set; }

        private const string DiscoveryThreads = """
            {"value":[
              {"id":11,"status":"fixed","threadContext":{"filePath":"/src/Demo/OrderWorker.cs","rightFileStart":{"line":11}},"comments":[{"content":"The catch block swallows the exception; log it at least.","commentType":"text","publishedDate":"2026-12-09T08:00:00Z","author":{"displayName":"Zoe Reviewer","uniqueName":"zoe@example.local"}}]},
              {"id":12,"status":"fixed","comments":[{"content":"Bitte keine leeren catch-Blöcke, mindestens loggen.","commentType":"text","author":{"displayName":"Ben Reviewer","uniqueName":"ben@example.local"}}]},
              {"id":13,"status":"active","comments":[{"content":"I explained this in the description of the change.","commentType":"text","author":{"displayName":"Demo Author","uniqueName":"author@example.local"}}]},
              {"id":14,"status":"active","comments":[{"content":"Coverage dropped below the threshold of the policy.","commentType":"text","author":{"displayName":"Build Bot","uniqueName":"bot@example.local"}}]},
              {"id":15,"status":"closed","comments":[{"content":"LGTM","commentType":"text","author":{"displayName":"Ben Reviewer","uniqueName":"ben@example.local"}}]},
              {"id":16,"status":"active","comments":[{"content":"Exception is swallowed.\n_YAAR · rule DEMO-001_","commentType":"text","author":{"displayName":"Carla Reviewer","uniqueName":"carla@example.local"}}]}
            ]}
            """;

        private static string Title(int id) => id switch
        {
            42 => "Add order worker",
            43 => "Add second worker",
            41 => "Order batching",
            _ => "Queue cleanup",
        };

        private string CompletedPullRequest(int id)
        {
            var pr = JsonNode.Parse(PullRequest(id))!.AsObject();
            pr["status"] = "completed";
            pr["closedDate"] = "2026-12-10T12:00:00Z";
            pr["reviewers"] = id == 41
                ? new JsonArray(new JsonObject { ["displayName"] = "[Demo]\\Architecture", ["vote"] = 10, ["isContainer"] = true })
                : new JsonArray(new JsonObject { ["displayName"] = "Demo Author", ["vote"] = 10 });
            return pr.ToJsonString();
        }

        private string PullRequest(int id) => new JsonObject
        {
            ["pullRequestId"] = id,
            ["title"] = Title(id),
            ["createdBy"] = new JsonObject { ["displayName"] = id == 43 ? "Other Author" : "Demo Author" },
            ["sourceRefName"] = "refs/heads/feature",
            ["targetRefName"] = "refs/heads/main",
            ["lastMergeSourceCommit"] = new JsonObject { ["commitId"] = SourceCommit },
            ["lastMergeTargetCommit"] = new JsonObject { ["commitId"] = targetCommit },
            ["creationDate"] = "2026-12-17T08:00:00Z",
            ["repository"] = new JsonObject { ["remoteUrl"] = cloneUrl },
        }.ToJsonString();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add((request.Method, request.RequestUri!.AbsolutePath));
            }

            var path = request.RequestUri!.AbsolutePath;
            var query = request.RequestUri!.Query;
            if (request.Method == HttpMethod.Patch && path.EndsWith("/threads/21", StringComparison.Ordinal))
            {
                YaarCommentClosed = true;
            }

            if (ThreadsFail && request.Method == HttpMethod.Get && path.EndsWith("/threads", StringComparison.Ordinal))
            {
                return Task.FromResult(Json("busy", HttpStatusCode.ServiceUnavailable));
            }

            if (Comments is { } comments && path.Contains("/threads", StringComparison.Ordinal))
            {
                return Task.FromResult(Json(Live(comments, request, path)));
            }

            var id = int.TryParse(path.Split('/').Reverse().FirstOrDefault(p => p.All(char.IsDigit) && p.Length > 0), out var n) ? n : 42;
            var json = path.EndsWith("/_apis/connectionData", StringComparison.Ordinal)
                    ? (User is null ? "{}" : new JsonObject { ["authenticatedUser"] = new JsonObject { ["id"] = "id-" + User.Replace(' ', '-'), ["providerDisplayName"] = User } }.ToJsonString())
                : path.EndsWith("/threads", StringComparison.Ordinal) && request.Method == HttpMethod.Get && YaarComment
                    ? YaarThreads
                : path.EndsWith("/threads", StringComparison.Ordinal) && request.Method == HttpMethod.Get && ReviewThreads
                    ? DiscoveryThreads
                : path.EndsWith("/threads", StringComparison.Ordinal) && request.Method == HttpMethod.Get
                    ? """{"value":[{"id":1,"status":"fixed","comments":[{"content":"🟡 **[minor | L2] DEMO-004 Public summary**"}]},{"id":2,"status":"active","comments":[{"content":"Please rename."}]}]}"""
                : path.EndsWith("/threads", StringComparison.Ordinal) ? """{"id":1}"""
                : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) && query.Contains("status=completed", StringComparison.Ordinal)
                    ? "{\"value\":[" + (Completed ? CompletedPullRequest(41) + "," + CompletedPullRequest(40) : "") + "]}"
                : path.EndsWith("/pullrequests", StringComparison.OrdinalIgnoreCase) ? "{\"value\":[" + PullRequest(42) + (Second ? "," + PullRequest(43) : "") + "]}"
                : path.Contains("/pullrequests/", StringComparison.OrdinalIgnoreCase) ? PullRequest(id)
                : """{"defaultBranch":"refs/heads/main"}""";
            return Task.FromResult(Json(json));
        }

        private static string Live(List<JsonObject> comments, HttpRequestMessage request, string path)
        {
            if (request.Method == HttpMethod.Get)
            {
                return new JsonObject { ["value"] = new JsonArray([.. comments.Select(c => (JsonNode)c.DeepClone())]) }.ToJsonString();
            }

            if (path.EndsWith("/threads", StringComparison.Ordinal))
            {
                var thread = JsonNode.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult())!.AsObject();
                thread["id"] = 100 + comments.Count;
                thread["status"] = "active";
                thread["comments"]![0]!["author"] = new JsonObject { ["displayName"] = "Poster" };
                comments.Add(thread);
                return thread.ToJsonString();
            }

            if (request.Method == HttpMethod.Patch)
            {
                comments.Single(c => path.EndsWith("/" + c["id"]!.ToJsonString(), StringComparison.Ordinal))["status"] = "closed";
            }

            return "{}";
        }

        /// <summary>The response goes to the caller, which disposes it.</summary>
        private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    /// <summary>Model calls to the fake models, everything else to the fake Azure DevOps.</summary>
    internal sealed class Routing(HttpMessageHandler azure) : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _azure = new(azure, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host != "llm.example.local")
            {
                return await _azure.SendAsync(request, cancellationToken);
            }

            if (request.Method == HttpMethod.Get)
            {
                var list = JsonSerializer.Serialize(new { data = new[] { new { id = "model-a" }, new { id = "model-b" }, new { id = "gpt-4.1-mini" }, new { id = "gpt-4.1" } } });
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list) };
            }

            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            var user = body["messages"]![1]!["content"]!.GetValue<string>();
            var system = body["messages"]![0]!["content"]!.GetValue<string>();
            var fake = azure as FakeAzure;
            var grouping = system.StartsWith(Yaar.Core.Review.FindingGroups.PromptStart, StringComparison.Ordinal);
            if (!grouping)
            {
                fake?.Asked.Enqueue(System.Text.RegularExpressions.Regex.Match(system, "# Rule ([A-Z]+-[0-9]+)").Groups[1].Value);
            }

            var content = grouping ? fake?.GroupAnswer?.Invoke(user) ?? """{"groups":[]}""" : fake?.ModelAnswer?.Invoke(system) is { } other ? other : user.Contains("// ignored", StringComparison.Ordinal)
                ? JsonSerializer.Serialize(new { findings = new[] { new { file = "src/Demo/OrderWorker.cs", line = 11, code = "catch (InvalidOperationException)", message = "Exception is swallowed.", fix = "Log the InvalidOperationException." } } })
                : """{"findings":[]}""";
            var answer = JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content } } },
                usage = new { prompt_tokens = 1000, completion_tokens = 100 },
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _azure.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
