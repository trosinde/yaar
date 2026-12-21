using System.Globalization;
using Yaar.Application;
using Yaar.Core;

namespace Yaar.Cli.Tests;

/// <summary><c>yaar settings export</c> and <c>import</c> (change add-settings-transfer), without a key store as on Linux.</summary>
public sealed class SettingsCommandTests : IDisposable
{
    private const string Password = "synthetic password 1";
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public SettingsCommandTests()
    {
        Directory.CreateDirectory(Rules);
        ProjectSettings.Save(Path.Join(_temp, "a", "projects.json"), new Project("demo", "https://devops.example.local/tfs/Coll/Demo/_git/app", Rules, "main"));
        SetupService.SetEndpoint(Path.Join(_temp, "a", "models.json"), "https://llm.example.local");
    }

    private string Rules => Path.Join(_temp, "rules");

    private string File => Path.Join(_temp, "my.yaar-settings");

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private (int? Code, string Output) Run(string computer, string[] args, params string[] passwords)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var typed = new Queue<string>(passwords);
        var environment = new YaarEnvironment(name => name switch
        {
            ProjectSettings.EnvironmentVariable => Path.Join(_temp, computer, "projects.json"),
            "YAAR_MODELS" => Path.Join(_temp, computer, "models.json"),
            "YAAR_API_KEY" when computer == "a" => "synthetic-test-key",
            _ => null,
        });
        var code = SettingsCommand.Run(args, output, new SettingsTransferService(environment), (_, _) => typed.Count > 0 ? typed.Dequeue() : null);
        return (code, output.ToString());
    }

    [Fact]
    public void Export_and_import_of_new_entries()
    {
        var (code, output) = Run("a", ["export", File, "--include-api-key"], Password, Password);
        Assert.Equal(0, code);
        Assert.Contains("API key included, valid until ", output, StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-test-key", output, StringComparison.Ordinal);

        var (dry, preview) = Run("b", ["import", File, "--dry-run"], Password);
        Assert.Equal(0, dry);
        Assert.Contains("x Model source: new - https://llm.example.local/v1", preview, StringComparison.Ordinal);
        Assert.Contains("API key: not possible - this system has no key store", preview, StringComparison.Ordinal);
        Assert.Contains("Nothing was written", preview, StringComparison.Ordinal);
        Assert.False(System.IO.File.Exists(Path.Join(_temp, "b", "models.json")));

        var (imported, text) = Run("b", ["import", File, "--delete-after"], Password);
        Assert.Equal(0, imported);
        Assert.Contains("Imported: Model source.", text, StringComparison.Ordinal);
        Assert.Contains("Project demo was left out", text, StringComparison.Ordinal);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(Path.Join(_temp, "b", "models.json")));
        Assert.False(System.IO.File.Exists(File));
    }

    [Fact]
    public void Changed_entries_only_with_overwrite()
    {
        SetupService.SetEndpoint(Path.Join(_temp, "b", "models.json"), "https://other.example.local");
        Run("a", ["export", File]);

        var (_, kept) = Run("b", ["import", File]);
        Assert.Contains("Model source: changed", kept, StringComparison.Ordinal);
        Assert.Contains("here: https://other.example.local/v1", kept, StringComparison.Ordinal);
        Assert.Contains("Nothing was imported.", kept, StringComparison.Ordinal);

        Run("b", ["import", File, "--overwrite"]);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(Path.Join(_temp, "b", "models.json")));
    }

    [Fact]
    public void Wrong_input_is_explained()
    {
        Assert.Contains("the two passwords differ", Run("a", ["export", File, "--include-api-key"], Password, "something else 2").Output, StringComparison.Ordinal);
        Assert.Contains("error: The password needs at least 12 characters.", Run("a", ["export", File, "--include-api-key"], "short", "short").Output, StringComparison.Ordinal);
        Assert.False(System.IO.File.Exists(File));
        Run("a", ["export", File, "--include-api-key"], Password, Password);
        Assert.Contains("exists already", Run("a", ["export", File], Password, Password).Output, StringComparison.Ordinal);
        Assert.Equal((1, "error: Wrong password or damaged file."), (Run("b", ["import", File], "another password").Code, Run("b", ["import", File], "another password").Output.Trim()));
        Assert.Null(Run("a", ["export", File, "--password", "x"]).Code);
        Assert.Null(Run("a", ["export"]).Code);
    }

    [Fact]
    public void Export_without_the_key_asks_for_no_password()
    {
        var asked = 0;
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var environment = new YaarEnvironment(name => name switch
        {
            ProjectSettings.EnvironmentVariable => Path.Join(_temp, "a", "projects.json"),
            "YAAR_MODELS" => Path.Join(_temp, "a", "models.json"),
            _ => null,
        });

        var code = SettingsCommand.Run(["export", File], output, new SettingsTransferService(environment), (_, _) => { asked++; return Password; });

        Assert.Equal((0, 0), (code, asked));
        Assert.Contains("API key not included, no expiry", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("cannot recover the password", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void No_expiry_is_accepted_with_a_note()
    {
        var (code, output) = Run("a", ["export", File, "--include-api-key", "--no-expiry"], Password, Password);

        Assert.Equal(0, code);
        Assert.Contains("--no-expiry is no longer needed: files without the API key never expire.", output, StringComparison.Ordinal);
        Assert.Contains("valid until ", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Import_of_a_file_without_password_reads_no_input()
    {
        Run("a", ["export", File]);

        var (code, output) = Run("b", ["import", File], "this would be read wrongly");

        Assert.Equal(0, code);
        Assert.Contains("Imported: Model source.", output, StringComparison.Ordinal);
    }
}
