using Yaar.Web.Data;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

public sealed class PermissionsTests
{
    private static Permissions Of(bool serverAdmin, params (int Project, ProjectRole Role)[] roles) =>
        new("id", "name", serverAdmin, roles.ToDictionary(r => r.Project, r => r.Role));

    [Fact]
    public void Reviewer_starts_no_review_and_sees_no_train_and_no_admin()
    {
        var reviewer = Of(false, (1, ProjectRole.Reviewer));

        Assert.False(reviewer.CanStartReview(1));
        Assert.False(reviewer.CanSeeTrain(1));
        Assert.False(reviewer.CanSeeAdmin);
        Assert.False(reviewer.CanEditProject(1));
        Assert.False(reviewer.CanManageMembers(1));
        Assert.True(reviewer.CanSeeProject(1));
        Assert.False(reviewer.CanSeeProject(2));
        Assert.Equal("Reviewer", reviewer.Title);
    }

    [Fact]
    public void Project_admin_acts_in_own_project_only()
    {
        var admin = Of(false, (1, ProjectRole.ProjectAdmin), (2, ProjectRole.Reviewer));

        Assert.True(admin.CanStartReview(1));
        Assert.False(admin.CanStartReview(2));
        Assert.True(admin.CanEditProject(1));
        Assert.False(admin.CanEditProject(2));
        Assert.True(admin.CanManageMembers(1));
        Assert.False(admin.CanManageMembers(3));
        Assert.False(admin.CanSeeProject(3));
        Assert.True(admin.CanSeeTrain(1));
        Assert.False(admin.CanSeeTrain(2));
        Assert.False(admin.CanCreateProjects);
        Assert.False(admin.CanDeleteProjects);
        Assert.False(admin.CanManageServer);
        Assert.Equal(new[] { 1 }, admin.AdministeredProjects);
    }

    [Fact]
    public void Server_admin_does_everything_everywhere()
    {
        var server = Of(true);

        Assert.True(server.CanStartReview(7));
        Assert.True(server.CanEditProject(7));
        Assert.True(server.CanSeeProject(7));
        Assert.True(server.CanCreateProjects && server.CanDeleteProjects && server.CanManageServer && server.CanSeeTrain(7) && server.CanSeeAdmin);
        Assert.Equal("Server admin", server.Title);
    }

    [Fact]
    public void Visible_lists_only_projects_with_a_role()
    {
        var reviewer = Of(false, (2, ProjectRole.Reviewer));
        var projects = new[] { new WebProject { Id = 1, Name = "b" }, new WebProject { Id = 2, Name = "a" } };

        Assert.Equal(new[] { "a" }, reviewer.Visible(projects).Select(p => p.Name));
        Assert.Equal(new[] { "a", "b" }, Of(true).Visible(projects).Select(p => p.Name));
        Assert.Empty(Permissions.Anonymous.Visible(projects));
    }

    [Theory]
    [InlineData("Reviewer", ProjectRole.Reviewer)]
    [InlineData("ProjectAdmin", ProjectRole.ProjectAdmin)]
    [InlineData("", null)]
    [InlineData("1", null)]
    [InlineData("Owner", null)]
    public void Posted_roles_are_read_strictly(string value, ProjectRole? expected) =>
        Assert.Equal(expected, FormValues.Parse(value));

    [Fact]
    public void Costs_only_for_admins_of_the_project_and_server_admins()
    {
        var reviewer = Of(false, (1, ProjectRole.Reviewer));
        var admin = Of(false, (1, ProjectRole.ProjectAdmin), (2, ProjectRole.Reviewer));
        var server = Of(true);

        Assert.False(reviewer.CanSeeCosts(1));
        Assert.True(admin.CanSeeCosts(1));
        Assert.False(admin.CanSeeCosts(2));
        Assert.True(server.CanSeeCosts(2));
    }
}
