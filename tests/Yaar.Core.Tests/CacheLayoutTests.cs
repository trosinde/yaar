using Yaar.Core.Cache;

namespace Yaar.Core.Tests;

public class CacheLayoutTests
{
    [Fact]
    public void Option_wins_over_environment() =>
        Assert.Equal("opt", CacheLayout.ResolveRoot("opt", _ => "env"));

    [Fact]
    public void Environment_variable_is_used_without_option() =>
        Assert.Equal("env", CacheLayout.ResolveRoot(null, name => name == "YAAR_CACHE" ? "env" : null));

    [Fact]
    public void Default_is_below_local_application_data()
    {
        var root = CacheLayout.ResolveRoot(null, _ => null);

        Assert.Equal(
            Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "cache"),
            root);
    }

    [Fact]
    public void Key_is_readable_with_a_hash()
    {
        var key = CacheLayout.Key(new Uri("https://dev.example.local/org/project/_git/repo"));

        Assert.Matches("^dev\\.example\\.local_org_project__git_repo-[0-9a-f]{8}$", key);
    }

    [Fact]
    public void Similar_paths_get_different_keys()
    {
        var plus = CacheLayout.Key(new Uri("https://dev.example.local/org/a+b"));
        var equals = CacheLayout.Key(new Uri("https://dev.example.local/org/a=b"));

        Assert.Equal(plus[..^9], equals[..^9]);
        Assert.NotEqual(plus, equals);
    }

    [Fact]
    public void Git_suffix_and_case_do_not_change_the_key() =>
        Assert.Equal(
            CacheLayout.Key(new Uri("https://dev.example.local/org/repo")),
            CacheLayout.Key(new Uri("https://Dev.Example.local/org/Repo.git/")));
}
