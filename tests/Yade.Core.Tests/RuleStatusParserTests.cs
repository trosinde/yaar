using Yade.Core;

namespace Yade.Core.Tests;

public class RuleStatusParserTests
{
    [Theory]
    [InlineData(null, RuleStatus.Draft)]
    [InlineData("", RuleStatus.Draft)]
    [InlineData("draft", RuleStatus.Draft)]
    [InlineData("observe", RuleStatus.Observe)]
    [InlineData(" Released ", RuleStatus.Released)]
    [InlineData("deprecated", RuleStatus.Deprecated)]
    public void Parse_returns_status(string? value, RuleStatus expected) =>
        Assert.Equal(expected, RuleStatusParser.Parse(value));

    [Fact]
    public void Parse_rejects_unknown_status() =>
        Assert.Throws<FormatException>(() => RuleStatusParser.Parse("sharp"));
}
