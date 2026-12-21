using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>Review results shared through YAAR Web (change add-review-results-sync, decision 125), against a fake server that
/// keeps reviews with the same service as YAAR Web. Synthetic data only.</summary>
public sealed class ReviewResultsSyncTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/Coll/Demo/_git/app";
    private const string Key = "yaar_rk_synthetic-results-key";
    private const string Address = "https://yaar.example.local:8443";

    private static readonly string _commitA = new('a', 40);
    private static readonly string _commitB = new('b', 40);

    private readonly string _root = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly FakeServer _server;
    private readonly Manager _anna;
    private readonly Manager _ben;

    public ReviewResultsSyncTests()
    {
        _server = new FakeServer(Path.Join(_root, "server", "reviews"));
        _anna = new Manager(Path.Join(_root, "anna"), _server);
        _ben = new Manager(Path.Join(_root, "ben"), _server);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static ReviewResult Review(int pr, string commit) =>
        new(Repo, pr, "Add the invoice export", "refs/heads/f", commit, new string('c', 40), Repo, null, ["DEMO-001"], [], [],
            [new ReviewFinding(1, "DEMO-001", "Dispose fields", "L2", Severity.Major, RuleStatus.Observe, "src/Shop/Invoice.cs", 5, "The field is not disposed.", null)],
            0.40m, [new RuleRun("DEMO-001", RuleOutcome.Finding, 1, "m", 100, 20, 0.40m)]);

    [Fact]
    public async Task Review_of_one_manager_reaches_the_other()
    {
        ReviewStore.Save(_anna.Reviews, Review(7, _commitA));

        var sent = await _anna.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        Assert.Equal((1, 0, 0, (string?)null), (sent.Sent, sent.Fetched, sent.Waiting, sent.Problem));
        Assert.Equal(SharedState.Shared, _anna.Sync.StateOf("demo", ReviewStore.Load(_anna.Reviews, Repo, 7)));

        var fetched = await _ben.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        Assert.Equal((0, 1), (fetched.Sent, fetched.Fetched));
        var review = ReviewStore.Load(_ben.Reviews, Repo, 7);
        Assert.NotNull(review.Imported);
        Assert.Equal(SharedState.FromColleague, _ben.Sync.StateOf("demo", review));

        // Ben's next sync sends nothing back: the review is imported.
        Assert.Equal(0, (await _ben.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken)).Sent);
        Assert.StartsWith("Last sync ", _ben.Sync.LastSync("demo")!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Newer_commit_wins_and_same_commit_stays_here()
    {
        ReviewStore.Save(_anna.Reviews, Review(7, _commitA));
        await _anna.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        ReviewStore.Save(_ben.Reviews, Review(7, _commitA));

        // Same commit: Ben keeps his own and sends it; the server keeps the youngest.
        var same = await _ben.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        Assert.Equal(0, same.Fetched);
        Assert.Null(ReviewStore.Load(_ben.Reviews, Repo, 7).Imported);

        // A newer commit of Anna replaces Ben's review.
        ReviewStore.Save(_anna.Reviews, Review(7, _commitB));
        await _anna.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        var newer = await _ben.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);
        Assert.Equal(1, newer.Fetched);
        Assert.Equal(_commitB, ReviewStore.Load(_ben.Reviews, Repo, 7).SourceCommit);
    }

    [Fact]
    public async Task Share_now_says_what_the_server_did()
    {
        ReviewStore.Save(_anna.Reviews, Review(8, _commitA));
        var review = ReviewStore.Load(_anna.Reviews, Repo, 8);
        Assert.Equal(SharedState.Waiting, _anna.Sync.StateOf("demo", review));

        var answer = await _anna.Sync.ShareAsync("demo", review, TestContext.Current.CancellationToken);

        Assert.Equal(("new", "Shared."), (answer.State, answer.Text));
        Assert.Equal(SharedState.Shared, _anna.Sync.StateOf("demo", review));
    }

    [Fact]
    public async Task Wrong_key_is_a_problem_of_the_sync_not_an_exception()
    {
        _anna.Sync.Configure("demo", _anna.Sync.Server("demo"), "yaar_rk_wrong");
        ReviewStore.Save(_anna.Reviews, Review(7, _commitA));

        var result = await _anna.Sync.SyncAsync("demo", [Repo], cancel: TestContext.Current.CancellationToken);

        Assert.Contains("refused the results key", result.Problem, StringComparison.Ordinal);
        Assert.Equal(1, result.Waiting);
        Assert.Contains("failed", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_server_reviews_are_only_here()
    {
        var alone = new ReviewResultsSync(new YaarEnvironment(_ => null, new MemoryKeys()), Path.Join(_root, "alone", "projects.json"), Path.Join(_root, "alone", "reviews"));

        Assert.Equal(SharedState.OnlyHere, alone.StateOf("demo", Review(7, _commitA)));
        Assert.Null(alone.Server("demo"));
    }

    [Theory]
    [InlineData("http://yaar.example.local", "Only https://")]
    [InlineData("https://user:secret@yaar.example.local", "must not hold")]
    [InlineData("yaar.example.local", "Type the address")]
    public void Address_must_be_https_without_secrets(string address, string problem) =>
        Assert.Contains(problem, ReviewResultsSync.CheckAddress(address), StringComparison.Ordinal);

    [Fact]
    public async Task Test_connection_without_key_says_where_to_get_one()
    {
        var probe = await _anna.Sync.ProbeAsync(new ResultsServer(Address, "demo"), null, cancel: TestContext.Current.CancellationToken);

        Assert.False(probe.Ok);
        Assert.Contains("Admin › Settings", probe.Problem, StringComparison.Ordinal);
        Assert.True((await _anna.Sync.ProbeAsync(new ResultsServer(Address, "demo"), null, "demo", TestContext.Current.CancellationToken)).Ok);
    }

    [Fact]
    public void Self_signed_certificate_only_with_its_confirmed_fingerprint()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=yaar.example.local", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var fingerprint = ReviewResultsSync.FingerprintOf(certificate);

        Assert.Matches("^([0-9A-F]{2}:){31}[0-9A-F]{2}$", fingerprint);
        Assert.False(ReviewResultsSync.Accepts(certificate, SslPolicyErrors.RemoteCertificateChainErrors, null));
        Assert.True(ReviewResultsSync.Accepts(certificate, SslPolicyErrors.RemoteCertificateChainErrors, fingerprint));
        Assert.False(ReviewResultsSync.Accepts(certificate, SslPolicyErrors.RemoteCertificateChainErrors, "ZZ:" + fingerprint[3..]));
        Assert.True(ReviewResultsSync.Accepts(certificate, SslPolicyErrors.None, null));
        Assert.False(ReviewResultsSync.Accepts(null, SslPolicyErrors.None, fingerprint));
    }

    /// <summary>A manager: its own projects file, reviews folder and key store, talking to the fake server.</summary>
    private sealed class Manager
    {
        public Manager(string folder, FakeServer server)
        {
            Directory.CreateDirectory(folder);
            Reviews = Path.Join(folder, "reviews");
            var keys = new MemoryKeys();
            Sync = new ReviewResultsSync(new YaarEnvironment(_ => null, keys, server), Path.Join(folder, "projects.json"), Reviews);
            Sync.Configure("demo", new ResultsServer(Address, "demo"), Key);
        }

        public string Reviews { get; }

        public ReviewResultsSync Sync { get; }
    }

    /// <summary>The review results API of YAAR Web, on the same service the server uses.</summary>
    private sealed class FakeServer(string reviews) : HttpMessageHandler
    {
        private readonly ReviewTransferService _transfer = new(reviews);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization?.Parameter != Key)
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            var path = request.RequestUri!.AbsolutePath;
            Assert.StartsWith("/api/projects/demo/reviews", path, StringComparison.Ordinal);
            if (request.Method == HttpMethod.Get && path.EndsWith("/reviews", StringComparison.Ordinal))
            {
                var list = _transfer.Summary([Repo]).Select(r => new { repository = r.Repository, pullRequest = r.PullRequest, sourceCommit = r.SourceCommit, saved = r.Saved.ToString("O", CultureInfo.InvariantCulture) });
                return Json(new { reviews = list });
            }

            if (request.Method == HttpMethod.Get)
            {
                var pr = int.Parse(path[(path.LastIndexOf('/') + 1)..], CultureInfo.InvariantCulture);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_transfer.ExportBytes("demo", [Repo], new ReviewExportOptions(PullRequests: [pr]))) };
            }

            var folder = Path.Join(reviews, "..", "imports");
            var token = await ReviewTransferService.ReceiveAsync(await request.Content!.ReadAsStreamAsync(cancellationToken), request.Content.Headers.ContentLength ?? 0, folder, cancellationToken);
            var file = ReviewTransferService.Received(folder, token)!;
            var plan = _transfer.Open(file, [Repo], laterWinsOnSameCommit: true);
            _transfer.Import(plan, [.. plan.Rows.Where(r => r.CanChoose).Select(r => r.Key)]);
            File.Delete(file);
            return Json(new { pullRequests = plan.Rows.Select(r => new { repository = r.Repository, pullRequest = r.PullRequest, state = r.StateText }) });
        }

        private static HttpResponseMessage Json(object value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), System.Text.Encoding.UTF8, "application/json") };
    }

    private sealed class MemoryKeys : IKeyStore
    {
        private readonly Dictionary<string, string> _entries = [];

        public string? Read(string target) => _entries.GetValueOrDefault(target);

        public void Write(string target, string secret) => _entries[target] = secret;

        public bool Delete(string target) => _entries.Remove(target);
    }
}
