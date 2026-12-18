using System.Globalization;
using Yade.Core.Models;

namespace Yade.Cli.Tests;

public sealed class ModelsCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public ModelsCommandTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private sealed class Fake(string body) : HttpMessageHandler
    {
        private HttpResponseMessage? _response;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _response = new HttpResponseMessage { Content = new StringContent(body) };
            return Task.FromResult(_response);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _response?.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private string Settings()
    {
        var file = Path.Join(_temp, "models.json");
        File.WriteAllText(file, """{"baseUrl":"https://llm.example.local/v1","prices":{"model-a":{"inputPerMillion":1,"outputPerMillion":4}}}""");
        return file;
    }

    [Fact]
    public void List_prints_one_line_per_model()
    {
        const string list = """{"data":[{"id":"model-b"},{"id":"model-a","max_input_tokens":1000000,"max_output_tokens":128000}]}""";
        using var output = new StringWriter();
        using var fake = new Fake(list);

        var code = ModelsCommand.Run(["list", "--models", Settings()], output, n => n == "YADE_API_KEY" ? "test-key" : null, fake);

        Assert.Equal(0, code);
        Assert.Equal(
            "model-a  1000000  128000  1.00/4.00 USD per 1M" + Environment.NewLine + "model-b  -  -  no price" + Environment.NewLine,
            output.ToString());
        Assert.DoesNotContain("test-key", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_login_needs_the_settings_file()
    {
        using var output = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);

        var code = ModelsCommand.Run(["copilot", "login", "--models", Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N"), "models.json")],
            output, _ => null);

        Assert.Equal(1, code);
        Assert.Contains("run yade setup first", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("yade models copilot login", CommandLine.Usage, StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_on_and_off_changes_only_that_setting()
    {
        var file = Settings();
        using var output = new StringWriter();

        Assert.Equal(0, ModelsCommand.Run(["copilot", "on", "--models", file], output, _ => null));
        var on = ModelSettings.Load(file);
        Assert.True(on.Copilot);
        Assert.Equal(new ModelPrice(1m, 4m), on.Prices["model-a"]);
        Assert.Equal(0, ModelsCommand.Run(["copilot", "off", "--models", file], output, _ => null));
        Assert.False(ModelSettings.Load(file).Copilot);
        Assert.Contains("GitHub Copilot models on", output.ToString(), StringComparison.Ordinal);
    }

    private sealed class MemoryStore : IKeyStore
    {
        public Dictionary<string, string> Entries { get; } = [];

        public string? Read(string target) => Entries.GetValueOrDefault(target);

        public void Write(string target, string secret) => Entries[target] = secret;

        public bool Delete(string target) => Entries.Remove(target);
    }

    [Fact]
    public void Key_set_reads_standard_input_and_clear_removes_it()
    {
        var store = new MemoryStore();
        using var output = new StringWriter();
        using var input = new StringReader("secret-key\n");

        var set = ModelsCommand.Run(["key", "set", "--models", Settings()], output, _ => null, store: store, input: input);
        var clear = ModelsCommand.Run(["key", "clear", "--models", Settings()], output, _ => null, store: store);
        var again = ModelsCommand.Run(["key", "clear", "--models", Settings()], output, _ => null, store: store);

        Assert.Equal((0, 0, 0), (set, clear, again));
        Assert.Equal(
            "Key stored." + Environment.NewLine + "Key removed." + Environment.NewLine + "No key was stored." + Environment.NewLine,
            output.ToString());
        Assert.DoesNotContain("secret-key", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(store.Entries);
    }

    [Fact]
    public void Key_set_without_input_or_store_is_an_error()
    {
        using var output = new StringWriter();
        using var empty = new StringReader("");

        var noInput = ModelsCommand.Run(["key", "set", "--models", Settings()], output, _ => null, store: new MemoryStore(), input: empty);
        var noStore = ModelsCommand.Run(["key", "set", "--models", Settings()], output, _ => null);

        Assert.Equal((1, 1), (noInput, noStore));
        Assert.Equal(
            "error: no key on standard input" + Environment.NewLine
            + "error: the credential store is only available on Windows" + Environment.NewLine,
            output.ToString());
    }

    [Fact]
    public void Missing_settings_file_is_an_error()
    {
        using var output = new StringWriter();
        var file = Path.Join(_temp, "none.json");

        var code = ModelsCommand.Run(["list", "--models", file], output, _ => null);

        Assert.Equal(1, code);
        Assert.Equal($"error: settings file not found: {file}" + Environment.NewLine, output.ToString());
    }

    [Fact]
    public void Unknown_command_returns_null()
    {
        using var output = new StringWriter();

        Assert.Null(ModelsCommand.Run(["delete"], output, _ => null));
    }
}
