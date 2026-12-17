namespace Yade.Core.Tests;

public class ProjectSettingsTests
{
    [Fact]
    public void Projects_are_saved_found_and_removed()
    {
        using var root = new TempRoot();
        var file = Path.Join(root.Root, "projects.json");

        ProjectSettings.Save(file, new Project("demo", "https://devops.example.local/tfs/C/Demo/_git/app", "C:/rules/demo"));
        ProjectSettings.Save(file, new Project("Alpha", "https://devops.example.local/tfs/C/Alpha/_git/a", "C:/rules/alpha"));
        ProjectSettings.Save(file, new Project("demo", "https://devops.example.local/tfs/C/Demo/_git/app2", "C:/rules/demo"));

        Assert.Equal(new[] { "Alpha", "demo" }, ProjectSettings.Load(file).Select(p => p.Name));
        Assert.EndsWith("app2", ProjectSettings.Find(file, "DEMO").Repository, StringComparison.Ordinal);
        Assert.True(ProjectSettings.Remove(file, "alpha"));
        Assert.False(ProjectSettings.Remove(file, "alpha"));
        Assert.StartsWith("unknown project 'x'; known: demo", Assert.Throws<InvalidOperationException>(() => ProjectSettings.Find(file, "x")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_file_means_no_projects()
    {
        using var root = new TempRoot();

        Assert.Empty(ProjectSettings.Load(Path.Join(root.Root, "projects.json")));
    }
}
