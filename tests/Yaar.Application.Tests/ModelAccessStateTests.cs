using System.Globalization;
using Yaar.Core.Models;

namespace Yaar.Application.Tests;

/// <summary>The rule for "is there model access?" (change change-model-access-optional, decision 87).</summary>
public sealed class ModelAccessStateTests : IDisposable
{
    private readonly string _folder = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly Dictionary<string, string?> _variables = [];
    private readonly MemoryKeys _keys = new();

    public ModelAccessStateTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File => Path.Join(_folder, "models.json");

    private YaarEnvironment Environment => new(name => _variables.GetValueOrDefault(name), _keys, new NoNetwork());

    private ModelAccessState State(bool signedIn = false) => new SetupService(Environment).Access(File, signedIn);

    [Fact]
    public void Without_settings_nothing_is_chosen()
    {
        Assert.Equal(ModelAccessState.NotChosen, State());
        Assert.Equal("No model source yet", ModelAccessRule.Reason(State()));
    }

    [Fact]
    public void An_endpoint_needs_a_key_from_the_store_or_the_environment()
    {
        SetupService.SetEndpoint(File, "https://llm.example.local");
        Assert.Equal(ModelAccessState.KeyMissing, State(signedIn: true));

        _variables["YAAR_API_KEY"] = "synthetic-test-key";
        Assert.Equal(ModelAccessState.Available, State());

        _variables.Clear();
        _keys.Write(ProtectedKeyStore.Target("YAAR_API_KEY"), "synthetic-test-key");
        Assert.Equal(ModelAccessState.Available, State());
    }

    [Fact]
    public void Copilot_needs_a_sign_in_or_a_token()
    {
        SetupService.SetModelSource(File, 2);
        Assert.Equal(ModelAccessState.SignInMissing, State());
        Assert.Equal(ModelAccessState.Available, State(signedIn: true));

        _variables[ModelService.CopilotTokenVariable] = "synthetic-token";
        Assert.Equal(ModelAccessState.Available, State());
    }

    [Fact]
    public void With_both_sources_one_usable_source_is_enough()
    {
        SetupService.SetEndpoint(File, "https://llm.example.local");
        SetupService.SetModelSource(File, 3);
        Assert.Equal(ModelAccessState.KeyMissing, State());
        Assert.Equal(ModelAccessState.Available, State(signedIn: true));

        // The endpoint without a key is left out instead of failing.
        using (var access = Environment.OpenModels(File))
        {
            Assert.False(access.Settings.Endpoint);
            Assert.True(access.Settings.Copilot);
        }

        _variables["YAAR_API_KEY"] = "synthetic-test-key";
        Assert.Equal(ModelAccessState.Available, State());
    }

    [Fact]
    public void None_for_now_keeps_the_endpoint_and_starts_no_call()
    {
        SetupService.SetEndpoint(File, "https://llm.example.local");
        _variables["YAAR_API_KEY"] = "synthetic-test-key";
        SetupService.SetModelSource(File, SetupService.NoSource);

        Assert.Equal(ModelAccessState.SwitchedOff, State(signedIn: true));
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(File));
        var problem = Assert.Throws<InvalidOperationException>(() => Environment.OpenModels(File));
        Assert.Contains("run yaar setup", problem.Message, StringComparison.Ordinal);
        Assert.Null(new ModelService(Environment).CatalogIfSetUp(File));
        Assert.Equal("No model source chosen.", new SetupService(Environment).RunModelCheck(File).Problem);

        SetupService.SetModelSource(File, 1);
        Assert.Equal(ModelAccessState.Available, State());
    }

    [Fact]
    public void None_for_now_works_without_a_settings_file()
    {
        SetupService.SetModelSource(File, SetupService.NoSource);

        Assert.Equal(ModelAccessState.SwitchedOff, State());
        Assert.Null(SetupService.CurrentEndpoint(File));
    }

    [Fact]
    public void Copilot_switched_off_without_an_endpoint_leaves_a_readable_file()
    {
        SetupService.SetModelSource(File, 2);
        Assert.True(ModelService.SetCopilot(File, on: false));
        Assert.Equal(ModelAccessState.SwitchedOff, State());
    }

    private sealed class MemoryKeys : IKeyStore
    {
        private readonly Dictionary<string, string> _entries = [];

        public string? Read(string target) => _entries.GetValueOrDefault(target);

        public void Write(string target, string secret) => _entries[target] = secret;

        public bool Delete(string target) => _entries.Remove(target);
    }

    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("no call expected");
    }
}
