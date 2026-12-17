using System.Text.Json;
using Yade.Core.Gym;

namespace Yade.Core.Tests;

public class HitTests
{
    private static TestCase Bad(int? line = 10) => new("API-001", "bad", Expectation.Finding, "src/A.cs", line, [], null, 1);

    private static readonly TestCase Good = new("API-001", "good", Expectation.Clean, "src/A.cs", null, [], null, 1);

    private static IReadOnlyList<Finding> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Findings.Parse(document.RootElement);
    }

    [Fact]
    public void Findings_are_parsed()
    {
        var findings = Parse("""{"findings":[{"file":"src/A.cs","line":12,"message":"m"},{"message":"no file"}]}""");

        Assert.Equal(new Finding("src/A.cs", 12, "m"), findings[0]);
        Assert.Equal(new Finding(null, null, "no file"), findings[1]);
    }

    [Fact]
    public void Answer_without_findings_list_is_an_error() =>
        Assert.Throws<InvalidOperationException>(() => Parse("""{"result":"ok"}"""));

    [Theory]
    [InlineData("src/A.cs", 10, true)]
    [InlineData("b/src/A.cs", 13, true)]
    [InlineData("src\\A.cs", 7, true)]
    [InlineData("src/A.cs", 14, false)]
    [InlineData("src/B.cs", 10, false)]
    public void Bad_case_hit_needs_file_and_nearby_line(string file, int line, bool hit) =>
        Assert.Equal(hit, Findings.IsHit(Bad(), [new Finding(file, line, "m")]));

    [Fact]
    public void Bad_case_without_expected_line_needs_only_the_file() =>
        Assert.True(Findings.IsHit(Bad(null), [new Finding("src/A.cs", null, "m")]));

    [Fact]
    public void Finding_without_file_is_no_hit() =>
        Assert.False(Findings.IsHit(Bad(), [new Finding(null, 10, "m")]));

    [Fact]
    public void Good_case_hit_means_no_finding()
    {
        Assert.True(Findings.IsHit(Good, []));
        Assert.False(Findings.IsHit(Good, [new Finding("src/A.cs", 1, "m")]));
    }
}
