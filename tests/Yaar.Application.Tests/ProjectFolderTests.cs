namespace Yaar.Application.Tests;

/// <summary>The files of deleted projects of YAAR Web (change fix-cache-limits).</summary>
public sealed class ProjectFolderTests : IDisposable
{
    private readonly string _projects = Path.Join(Path.GetTempPath(), "yaar-projects-" + Guid.NewGuid().ToString("N"));

    public ProjectFolderTests() => Directory.CreateDirectory(_projects);

    public void Dispose() => Directory.Delete(_projects, recursive: true);

    private string Project(string name)
    {
        var folder = Path.Join(_projects, name);
        Directory.CreateDirectory(Path.Join(folder, "reviews"));
        File.WriteAllText(Path.Join(folder, "reviews", "x.json"), "{}");
        return folder;
    }

    [Fact]
    public void Deleting_a_project_removes_its_folder_and_no_other()
    {
        var demo = Project("demo");
        var other = Project("other");
        File.SetAttributes(Path.Join(demo, "reviews", "x.json"), FileAttributes.ReadOnly);

        Assert.True(ProjectWorkspace.Delete(demo));
        Assert.True(ProjectWorkspace.Delete(demo));

        Assert.Equal(new[] { other }, Directory.GetDirectories(_projects));
    }

    [Fact]
    public void The_daily_clean_up_touches_only_folders_of_deleted_projects()
    {
        var other = Project("other");
        Project(".deleted-0123");

        ProjectWorkspace.RemoveDeleted(_projects);

        Assert.Equal(new[] { other }, Directory.GetDirectories(_projects));
    }
}
