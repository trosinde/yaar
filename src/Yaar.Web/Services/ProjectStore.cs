using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>Settings of a project as the form edits them; empty <see cref="NewToken"/> and <see cref="NewApiKey"/> keep
/// what is stored.</summary>
public class ProjectSettingsInput
{
    public string TechnicalUser { get; set; } = "";
    public string NewToken { get; set; } = "";
    public string RulesRepository { get; set; } = "";
    public string RulesBranch { get; set; } = "main";
    public string CodeRepositories { get; set; } = "";
    public string ModelEndpoint { get; set; } = "";
    public string NewApiKey { get; set; } = "";
    public int PollMinutes { get; set; } = 15;
    public bool AutoReview { get; set; }
    public bool WebhookActive { get; set; }
}

/// <summary>Result of "Test connection" of one project.</summary>
public sealed record ConnectionReport(IReadOnlyList<RepositoryConnection> Repositories, ModelConnection? Models);

/// <summary>Projects of the server and the rights of the person asking (design D3, D4, D6).</summary>
public sealed partial class ProjectStore(WebDb db, UserManager<WebUser> users, SecretBox secrets, ConnectionCheckService checks, WebPaths paths, ReviewJobs jobs)
{
    private readonly WebDb _db = db ?? throw new ArgumentNullException(nameof(db));
    private readonly UserManager<WebUser> _users = users ?? throw new ArgumentNullException(nameof(users));
    private readonly SecretBox _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
    private readonly ConnectionCheckService _checks = checks ?? throw new ArgumentNullException(nameof(checks));
    private readonly WebPaths _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly ReviewJobs _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));

    /// <summary>The rights of a signed-in principal, read from the database on every request.</summary>
    public async Task<Permissions> PermissionsOfAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity?.IsAuthenticated != true)
        {
            return Permissions.Anonymous;
        }

        var user = await _users.GetUserAsync(principal).ConfigureAwait(false);
        if (user is null)
        {
            return Permissions.Anonymous;
        }

        var admin = await _users.IsInRoleAsync(user, WebDb.ServerAdminRole).ConfigureAwait(false);
        var roles = await _db.Memberships.Where(m => m.UserId == user.Id).ToDictionaryAsync(m => m.ProjectId, m => m.Role).ConfigureAwait(false);
        return new Permissions(user.Id, user.UserName ?? "", admin, roles);
    }

    public async Task<IReadOnlyList<WebProject>> AllAsync() =>
        await _db.Projects.OrderBy(p => p.Name).ToListAsync().ConfigureAwait(false);

    public Task<WebProject?> FindAsync(string name) => _db.Projects.FirstOrDefaultAsync(p => p.Name == name);

    /// <summary>A new project; only the name, the rest comes from its settings page.</summary>
    public async Task<(WebProject? Project, string? Error)> CreateAsync(string name, string by)
    {
        name = (name ?? "").Trim();
        if (!ValidName().IsMatch(name))
        {
            return (null, "Use 2 to 40 lower-case letters, digits and hyphens, starting with a letter.");
        }

        if (await _db.Projects.AnyAsync(p => p.Name == name).ConfigureAwait(false))
        {
            return (null, $"A project {name} exists already.");
        }

        // Nothing of a deleted project with the same name may show up in the new one.
        if (!ProjectWorkspace.Delete(_paths.ProjectFolder(name)))
        {
            return (null, $"Files of a deleted project {name} are still in use; try again in a minute.");
        }

        var project = new WebProject { Name = name, CreatedAt = DateTimeOffset.UtcNow };
        _db.Projects.Add(project);
        await _db.SaveChangesAsync().ConfigureAwait(false);
        await AuditAsync(by, $"created project {name}").ConfigureAwait(false);
        return (project, null);
    }

    /// <summary>Saves the settings; a typed token or key replaces the stored one, an empty field keeps it.</summary>
    public async Task SaveAsync(WebProject project, ProjectSettingsInput input, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(input);
        project.TechnicalUser = input.TechnicalUser.Trim();
        project.RulesRepository = input.RulesRepository.Trim();
        project.RulesBranch = string.IsNullOrWhiteSpace(input.RulesBranch) ? "main" : input.RulesBranch.Trim();
        project.CodeRepositories = string.Join('\n', Lines(input.CodeRepositories));
        project.ModelEndpoint = input.ModelEndpoint.Trim();
        project.PollMinutes = Math.Clamp(input.PollMinutes, 1, 1440);
        project.AutoReview = input.AutoReview;
        project.WebhookActive = input.WebhookActive && project.ProtectedWebhookSecret is not null;
        if (!string.IsNullOrWhiteSpace(input.NewToken))
        {
            project.ProtectedToken = _secrets.Protect(input.NewToken.Trim());
        }

        if (!string.IsNullOrWhiteSpace(input.NewApiKey))
        {
            project.ProtectedApiKey = _secrets.Protect(input.NewApiKey.Trim());
        }

        await _db.SaveChangesAsync().ConfigureAwait(false);
        await AuditAsync(by, $"saved settings of {project.Name}").ConfigureAwait(false);
    }

    /// <summary>A new webhook secret for the project, stored encrypted; returned once to be shown.</summary>
    public async Task<string> NewWebhookSecretAsync(WebProject project, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        var secret = WebhookReceiver.NewSecret();
        project.ProtectedWebhookSecret = _secrets.Protect(secret);
        await _db.SaveChangesAsync().ConfigureAwait(false);
        await AuditAsync(by, $"made a new webhook secret for {project.Name}").ConfigureAwait(false);
        return secret;
    }

    /// <summary>A new results key for managers (change add-review-results-sync), stored encrypted; returned once to be shown. The
    /// old key stops at once.</summary>
    public async Task<string> NewResultsKeyAsync(WebProject project, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        var key = ReviewResultsSync.KeyPrefix + WebhookReceiver.NewSecret();
        project.ProtectedResultsKey = _secrets.Protect(key);
        await _db.SaveChangesAsync().ConfigureAwait(false);
        await AuditAsync(by, $"made a new results key for {project.Name}").ConfigureAwait(false);
        return key;
    }

    /// <summary>Deletes a project and its memberships; the rules stay in the rule repository.</summary>
    public async Task DeleteAsync(WebProject project, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        _jobs.StopAll(project.Id, by);
        _db.Projects.Remove(project);
        await _db.SaveChangesAsync().ConfigureAwait(false);
        ProjectWorkspace.Delete(_paths.ProjectFolder(project.Name));
        await AuditAsync(by, $"deleted project {project.Name}").ConfigureAwait(false);
    }

    /// <summary>Checks rule and code repositories with the project's token and lists the models with its key.</summary>
    public ConnectionReport TestConnection(WebProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var token = _secrets.Unprotect(project.ProtectedToken);
        var repositories = new List<RepositoryConnection>();
        foreach (var repository in new[] { project.RulesRepository }.Concat(Lines(project.CodeRepositories)).Where(r => r.Length > 0))
        {
            repositories.Add(_checks.CheckRepository(repository, token));
        }

        ModelConnection? models = null;
        if (Uri.TryCreate(project.ModelEndpoint, UriKind.Absolute, out var endpoint))
        {
            models = _checks.CheckModels(endpoint, _secrets.Unprotect(project.ProtectedApiKey));
        }
        else if (project.ModelEndpoint.Length > 0)
        {
            models = new ModelConnection(false, [], "the model endpoint is no address");
        }

        return new ConnectionReport(repositories, models);
    }

    /// <summary>Members of a project with their user.</summary>
    public async Task<IReadOnlyList<(Membership Membership, WebUser User)>> MembersAsync(int projectId)
    {
        var rows = await (from m in _db.Memberships
                          join u in _db.Users on m.UserId equals u.Id
                          where m.ProjectId == projectId
                          orderby u.UserName
                          select new { m, u }).ToListAsync().ConfigureAwait(false);
        return [.. rows.Select(r => (r.m, r.u))];
    }

    public static IReadOnlyList<string> Lines(string? text) =>
        [.. (text ?? "").Split(['\n', '\r', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private async Task AuditAsync(string who, string what)
    {
        _db.AuditEntries.Add(new AuditEntry { At = DateTimeOffset.UtcNow, Who = who, What = what });
        await _db.SaveChangesAsync().ConfigureAwait(false);
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{1,39}$")]
    private static partial Regex ValidName();
}
