using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Core.Tests;

/// <summary>Decision 80: a finding speaks about its place in the code, checked without a model and corrected once.</summary>
public sealed class CodeReferenceTests
{
    private const string File = "src/Demo/OrderWorker.cs";
    private const string Catch = "catch (InvalidOperationException)";

    private static readonly string _code = ExpectedFindings.Load(Repo.Demo()).For("DEMO-001")[0].Files[0].Content;

    private static string? Read(string path) => path == File ? _code : null;

    private static Finding Good => new(File, 11, "The InvalidOperationException of Process() is lost.", "Log the InvalidOperationException.", Catch);

    [Fact]
    public void Complete_finding_lacks_nothing()
    {
        var result = CodeReference.Check(Good, Read);

        Assert.Empty(result.Missing);
        Assert.Equal(Good, result.Finding);
    }

    [Theory]
    [InlineData("  catch   (InvalidOperationException)  ", 11, 11)]
    [InlineData("+        catch (InvalidOperationException)", 11, 11)]
    [InlineData("11:         catch (InvalidOperationException)", 11, 11)]
    [InlineData("`catch (InvalidOperationException)`", 11, 11)]
    [InlineData("(InvalidOperationException)", 11, 11)]
    [InlineData("\n{\ncatch (InvalidOperationException)\n{", 11, 11)]
    [InlineData(Catch, 3, 11)]
    [InlineData(Catch, null, 11)]
    public void Line_follows_the_quote(string code, int? line, int expected)
    {
        var result = CodeReference.Check(Good with { Code = code, Line = line }, Read);

        Assert.Empty(result.Missing);
        Assert.Equal((Catch, (int?)expected), (result.Finding.Code, result.Finding.Line));
    }

    [Fact]
    public void Nearest_of_equal_lines_is_taken()
    {
        static string Twice(string _) => "a();\nlog.Write(x);\nb();\nc();\nd();\nlog.Write(x);\n";

        Assert.Equal(6, CodeReference.Check(Good with { Code = "log.Write(x);", Line = 5 }, Twice).Finding.Line);
        Assert.Equal(2, CodeReference.Check(Good with { Code = "log.Write(x);", Line = 1 }, Twice).Finding.Line);
    }

    [Theory]
    [InlineData(null, "\"code\" is missing")]
    [InlineData("{", "\"code\" is missing")]
    [InlineData("catch (Exception)", "does not stand in")]
    public void Quote_that_is_not_in_the_file_is_missing(string? code, string expected)
    {
        var result = CodeReference.Check(Good with { Code = code }, Read);

        Assert.Contains(expected, Assert.Single(result.Missing), StringComparison.Ordinal);
        Assert.Equal(((string?)null, (int?)11), (result.Finding.Code, result.Finding.Line));
    }

    [Fact]
    public void General_text_names_nothing_of_the_code()
    {
        var result = CodeReference.Check(Good with { Message = "Exceptions must be logged.", Fix = "Add logging to the catch block." }, Read);

        Assert.Contains("name nothing of the code", Assert.Single(result.Missing), StringComparison.Ordinal);
        Assert.Equal(Catch, result.Finding.Code);
    }

    [Fact]
    public void Missing_texts_and_file_are_named()
    {
        Assert.Contains("\"message\" is missing", CodeReference.Check(Good with { Message = " " }, Read).Missing);
        Assert.Contains("\"fix\" is missing", CodeReference.Check(Good with { Fix = null }, Read).Missing);
        Assert.Contains("\"file\" is missing", CodeReference.Check(Good with { File = null }, Read).Missing);
        Assert.Contains("the change has no file 'src/Other.cs'", CodeReference.Check(Good with { File = "src/Other.cs" }, Read).Missing);
        Assert.Contains("the change has no file '../x.cs'",
            CodeReference.Check(Good with { File = "../x.cs" }, _ => throw new ArgumentException("outside")).Missing);
        Assert.Empty(CodeReference.Check(Good with { File = "b/" + File }, Read).Missing);
    }

    private const string Vague = """{"file":"src/Demo/OrderWorker.cs","line":11,"message":"Exceptions must be logged.","fix":"Add logging."}""";
    private const string Exact = """{"file":"src/Demo/OrderWorker.cs","line":11,"code":"catch (InvalidOperationException)","message":"Process() may fail unseen.","fix":"Log the InvalidOperationException."}""";
    private const string Elsewhere = """{"file":"src/Demo/Other.cs","line":1,"code":"x","message":"m","fix":"f"}""";

    private static string Answer(params string[] findings) => "{\"findings\":[" + string.Join(',', findings) + "]}";

    private static async Task<(RuleAnswer Answer, List<string> Questions)> Ask(string first, (int Status, string Content) second)
    {
        var questions = new List<string>();
        using var endpoint = new GymFakeEndpoint(["model-a"], (_, user, _) =>
        {
            questions.Add(user);
            return questions.Count == 1 ? (200, first) : second;
        });
        using var http = new HttpClient(endpoint);
        var settings = new ModelSettings(new Uri("https://llm.example.local/v1/"), "YAAR_API_KEY", new Dictionary<string, ModelPrice>());
        var answer = await RuleCall.AskAsync(new ModelGateway(settings, http, "test-key"), new ModelInfo("model-a", null, null, new ModelPrice(1m, 1m)),
            "system", "Change: …\n", new ReadFileTool(Read), cancellationToken: TestContext.Current.CancellationToken);
        return (answer, questions);
    }

    [Fact]
    public async Task Complete_answer_costs_one_call()
    {
        var (answer, questions) = await Ask(Answer(Exact), (200, Answer()));

        Assert.Single(questions);
        Assert.False(answer.Corrected);
        Assert.Equal((1000L, 100L), (answer.InputTokens, answer.OutputTokens));
    }

    [Fact]
    public async Task Vague_finding_is_corrected_once()
    {
        var (answer, questions) = await Ask(Answer(Exact, Vague), (200, Answer(Exact)));

        Assert.Equal(2, questions.Count);
        Assert.StartsWith("Change: …\n", questions[1], StringComparison.Ordinal);
        Assert.Contains("1. src/Demo/OrderWorker.cs:11 Exceptions must be logged.\n   - \"code\" is missing", questions[1], StringComparison.Ordinal);
        Assert.Contains("exactly these 1 findings", questions[1], StringComparison.Ordinal);
        Assert.Equal(2, answer.Findings.Count);
        Assert.All(answer.Findings, f => Assert.Equal(Catch, f.Code));
        Assert.True(answer.Corrected);
        Assert.Equal((2000L, 200L, 0.0022m), (answer.InputTokens, answer.OutputTokens, answer.CostUsd!.Value));
    }

    [Fact]
    public async Task Failed_correction_keeps_the_finding_and_counts_its_cost()
    {
        var (answer, questions) = await Ask(Answer(Vague), (200, "Sorry."));

        Assert.Equal(3, questions.Count);
        Assert.Single(answer.Findings);
        Assert.Equal((3000L, 300L), (answer.InputTokens, answer.OutputTokens));
    }

    [Fact]
    public async Task Real_line_counts_more_than_the_texts()
    {
        const string General = """{"file":"src/Demo/OrderWorker.cs","line":11,"code":"catch (InvalidOperationException)","message":"Exceptions must be logged.","fix":"Add logging."}""";

        var (answer, _) = await Ask(Answer(Vague), (200, Answer(General)));

        Assert.Equal(Catch, Assert.Single(answer.Findings).Code);
    }

    [Theory]
    [InlineData(200, "{\"findings\":[]}")]
    [InlineData(200, "{\"findings\":[" + Vague + "]}")]
    [InlineData(200, "{\"findings\":[" + Exact + "," + Exact + "]}")]
    [InlineData(200, "{\"findings\":[" + Elsewhere + "]}")]
    [InlineData(200, "{\"other\":1}")]
    [InlineData(502, "gateway down")]
    public async Task Useless_correction_keeps_the_first_answer(int status, string second)
    {
        var (answer, _) = await Ask(Answer(Vague), (status, second));

        var finding = Assert.Single(answer.Findings);
        Assert.Equal((File, (int?)11, "Exceptions must be logged.", (string?)null), (finding.File, finding.Line, finding.Message, finding.Code));
        Assert.True(answer.Corrected);
    }
}
