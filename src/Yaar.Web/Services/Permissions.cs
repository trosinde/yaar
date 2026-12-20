using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>What one signed-in person may do (design D6). Every page and action asks here; the navigation uses the same
/// answers to hide entries. Hiding is not protection: pages check again on the server.</summary>
public sealed class Permissions
{
    private readonly Dictionary<int, ProjectRole> _roles;

    public Permissions(string userId, string userName, bool serverAdmin, IReadOnlyDictionary<int, ProjectRole> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        UserId = userId ?? "";
        UserName = userName ?? "";
        IsServerAdmin = serverAdmin;
        _roles = new Dictionary<int, ProjectRole>(roles);
    }

    /// <summary>Nobody signed in.</summary>
    public static Permissions Anonymous { get; } = new("", "", false, new Dictionary<int, ProjectRole>());

    public string UserId { get; }

    public string UserName { get; }

    public bool IsServerAdmin { get; }

    public bool IsSignedIn => UserId.Length > 0;

    /// <summary>The role in a project, or null without one.</summary>
    public ProjectRole? RoleIn(int projectId) => _roles.TryGetValue(projectId, out var role) ? role : null;

    public bool CanSeeProject(int projectId) => IsServerAdmin || _roles.ContainsKey(projectId);

    /// <summary>The projects this person may see, from all projects of the server.</summary>
    public IReadOnlyList<WebProject> Visible(IEnumerable<WebProject> projects)
    {
        ArgumentNullException.ThrowIfNull(projects);
        return [.. projects.Where(p => CanSeeProject(p.Id)).OrderBy(p => p.Name, StringComparer.Ordinal)];
    }

    public bool IsProjectAdmin(int projectId) => RoleIn(projectId) == ProjectRole.ProjectAdmin;

    /// <summary>Azure DevOps, repositories, model access of a project.</summary>
    public bool CanEditProject(int projectId) => IsServerAdmin || IsProjectAdmin(projectId);

    /// <summary>Add people to a project, change their role there, reset their password.</summary>
    public bool CanManageMembers(int projectId) => IsServerAdmin || IsProjectAdmin(projectId);

    public bool CanCreateProjects => IsServerAdmin;

    public bool CanDeleteProjects => IsServerAdmin;

    /// <summary>All users, server admins, the server page.</summary>
    public bool CanManageServer => IsServerAdmin;

    /// <summary>A review started by hand costs money, so only admins start one; reviewers only see results of scheduled and
    /// webhook reviews (owner decision 19.12.2026).</summary>
    public bool CanStartReview(int projectId) => IsServerAdmin || IsProjectAdmin(projectId);

    /// <summary>Costs and rule development of a project: only its admins and server admins; reviewers see no money (change
    /// add-web-costs).</summary>
    public bool CanSeeCosts(int projectId) => IsServerAdmin || IsProjectAdmin(projectId);

    /// <summary>The area Train of a project: rules, gym, release. Only for its admins, also when the person is admin of another project
    /// (change fix-web-train-rights).</summary>
    public bool CanSeeTrain(int projectId) => IsServerAdmin || IsProjectAdmin(projectId);

    /// <summary>The Admin entry of the activity bar.</summary>
    public bool CanSeeAdmin => IsServerAdmin || _roles.ContainsValue(ProjectRole.ProjectAdmin);

    /// <summary>The projects this person administers (server admins: none listed here, they see all).</summary>
    public IReadOnlyList<int> AdministeredProjects => [.. _roles.Where(r => r.Value == ProjectRole.ProjectAdmin).Select(r => r.Key).Order()];

    /// <summary>The role as the header shows it.</summary>
    public string Title => IsServerAdmin ? "Server admin" : _roles.ContainsValue(ProjectRole.ProjectAdmin) ? "Project admin" : _roles.Count > 0 ? "Reviewer" : "No project";

    public static string Name(ProjectRole role) => role == ProjectRole.ProjectAdmin ? "Project admin" : "Reviewer";
}
