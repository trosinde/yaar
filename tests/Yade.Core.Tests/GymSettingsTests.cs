namespace Yade.Core.Tests;

public class GymSettingsTests
{
    [Fact]
    public void Gym_settings_are_read()
    {
        using var root = new TempRoot().With("yade.json", """{ "gym": { "minBadCases": 2, "minGoodCases": 3, "models": ["model-a", "model-b", "model-a"] } }""");
        var errors = new List<RuleError>();

        var gym = YadeConfig.Load(root.Root, errors).Gym;

        Assert.Empty(errors);
        Assert.Equal(2, gym.MinBadCases);
        Assert.Equal(3, gym.MinGoodCases);
        Assert.Equal(new[] { "model-a", "model-b" }, gym.Models);
    }

    [Fact]
    public void Missing_gym_gives_defaults()
    {
        using var root = new TempRoot().With("yade.json", """{ "defaultModel": "model-a" }""");

        var gym = YadeConfig.Load(root.Root, new List<RuleError>()).Gym;

        Assert.Equal(1, gym.MinBadCases);
        Assert.Equal(1, gym.MinGoodCases);
        Assert.Empty(gym.Models);
    }

    [Theory]
    [InlineData("""{ "gym": { "minBadCases": 0 } }""", "gym.minBadCases: expected a whole number of at least 1")]
    [InlineData("""{ "gym": { "models": "model-a" } }""", "gym.models: expected a list of model ids")]
    [InlineData("""{ "gym": [] }""", "gym: expected an object")]
    public void Bad_gym_settings_are_reported(string json, string message)
    {
        using var root = new TempRoot().With("yade.json", json);
        var errors = new List<RuleError>();

        YadeConfig.Load(root.Root, errors);

        Assert.Contains(message, Assert.Single(errors).Message, StringComparison.Ordinal);
    }
}
