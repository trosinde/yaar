using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yade.Web.Data;

namespace Yade.Web.Services;

/// <summary>Result of an account action: the error in words, or the one-time password to show once.</summary>
public sealed record AccountResult(bool Ok, string? Error, string? OneTimePassword = null, string? UserId = null)
{
    public static AccountResult Fail(string error) => new(false, error);
}

/// <summary>Accounts of YADE Web (design D7): first server admin, new users with one-time passwords, members of a project,
/// server admins, lock and reset. Writes an audit entry for every change; never a password.</summary>
public sealed class AccountService(WebDb db, UserManager<WebUser> users)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
    private readonly WebDb _db = db ?? throw new ArgumentNullException(nameof(db));
    private readonly UserManager<WebUser> _users = users ?? throw new ArgumentNullException(nameof(users));

    /// <summary>A password of 16 characters without look-alike letters, with upper case, lower case and a digit.</summary>
    public static string NewOneTimePassword()
    {
        while (true)
        {
            var password = RandomNumberGenerator.GetString(Alphabet, 16);
            if (password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit))
            {
                return password;
            }
        }
    }

    public Task<bool> AnyUserAsync() => _db.Users.AnyAsync();

    /// <summary>The first account; it becomes server admin. Refused once any user exists.</summary>
    public async Task<AccountResult> CreateFirstServerAdminAsync(string userName, string displayName, string password)
    {
        if (await AnyUserAsync().ConfigureAwait(false))
        {
            return AccountResult.Fail("The first server admin exists already.");
        }

        var user = NewUser(userName, displayName, null, "first start");
        var created = await _users.CreateAsync(user, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return AccountResult.Fail(Describe(created));
        }

        await _users.AddToRoleAsync(user, WebDb.ServerAdminRole).ConfigureAwait(false);
        await AuditAsync(user.UserName!, "created the first server admin").ConfigureAwait(false);
        return new AccountResult(true, null, null, user.Id);
    }

    /// <summary>A new user with a one-time password; <paramref name="by"/> is the admin's user name.</summary>
    public async Task<AccountResult> CreateUserAsync(string userName, string displayName, string? companyId, string by)
    {
        userName = (userName ?? "").Trim();
        if (userName.Length == 0)
        {
            return AccountResult.Fail("Enter a user name.");
        }

        if (await _users.FindByNameAsync(userName).ConfigureAwait(false) is not null)
        {
            return AccountResult.Fail($"The user name {userName} is taken.");
        }

        var password = NewOneTimePassword();
        var user = NewUser(userName, displayName, companyId, by);
        user.MustChangePassword = true;
        var created = await _users.CreateAsync(user, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return AccountResult.Fail(Describe(created));
        }

        await AuditAsync(by, $"created user {userName}").ConfigureAwait(false);
        return new AccountResult(true, null, password, user.Id);
    }

    /// <summary>A new one-time password: unlocks the account and ends its sessions.</summary>
    public async Task<AccountResult> ResetPasswordAsync(WebUser user, string by)
    {
        ArgumentNullException.ThrowIfNull(user);
        var password = NewOneTimePassword();
        var token = await _users.GeneratePasswordResetTokenAsync(user).ConfigureAwait(false);
        var reset = await _users.ResetPasswordAsync(user, token, password).ConfigureAwait(false);
        if (!reset.Succeeded)
        {
            return AccountResult.Fail(Describe(reset));
        }

        user.MustChangePassword = true;
        await _users.UpdateAsync(user).ConfigureAwait(false);
        await _users.SetLockoutEndDateAsync(user, null).ConfigureAwait(false);
        await _users.ResetAccessFailedCountAsync(user).ConfigureAwait(false);
        await _users.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        await AuditAsync(by, $"set a one-time password for {user.UserName}").ConfigureAwait(false);
        return new AccountResult(true, null, password, user.Id);
    }

    /// <summary>A server admin may reset anyone; a project admin only people whose every role lies in projects they
    /// administer and who are no server admin, so nobody takes over an account with more rights.</summary>
    public async Task<bool> MayResetAsync(Permissions rights, WebUser target)
    {
        ArgumentNullException.ThrowIfNull(rights);
        ArgumentNullException.ThrowIfNull(target);
        if (rights.IsServerAdmin)
        {
            return true;
        }

        if (target.Id == rights.UserId || await _users.IsInRoleAsync(target, WebDb.ServerAdminRole).ConfigureAwait(false))
        {
            return false;
        }

        var projects = await _db.Memberships.Where(m => m.UserId == target.Id).Select(m => m.ProjectId).ToListAsync().ConfigureAwait(false);
        return projects.Count > 0 && projects.All(rights.IsProjectAdmin);
    }

    /// <summary>Changes the user's own password; clears the one-time mark.</summary>
    public async Task<AccountResult> ChangePasswordAsync(WebUser user, string current, string next)
    {
        ArgumentNullException.ThrowIfNull(user);
        var changed = await _users.ChangePasswordAsync(user, current ?? "", next ?? "").ConfigureAwait(false);
        if (!changed.Succeeded)
        {
            return AccountResult.Fail(Describe(changed));
        }

        user.MustChangePassword = false;
        await _users.UpdateAsync(user).ConfigureAwait(false);
        await AuditAsync(user.UserName!, "changed the password").ConfigureAwait(false);
        return new AccountResult(true, null);
    }

    /// <summary>Gives a user a role in a project, or removes the user from it with <paramref name="role"/> null.</summary>
    public async Task SetMembershipAsync(string userId, int projectId, ProjectRole? role, string by)
    {
        var existing = await _db.Memberships.FirstOrDefaultAsync(m => m.UserId == userId && m.ProjectId == projectId).ConfigureAwait(false);
        var project = await _db.Projects.Where(p => p.Id == projectId).Select(p => p.Name).FirstOrDefaultAsync().ConfigureAwait(false) ?? projectId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var name = await _db.Users.Where(u => u.Id == userId).Select(u => u.UserName).FirstOrDefaultAsync().ConfigureAwait(false) ?? userId;
        if (role is null)
        {
            if (existing is not null)
            {
                _db.Memberships.Remove(existing);
                await _db.SaveChangesAsync().ConfigureAwait(false);
                await AuditAsync(by, $"removed {name} from {project}").ConfigureAwait(false);
            }

            return;
        }

        if (existing is null)
        {
            _db.Memberships.Add(new Membership { UserId = userId, ProjectId = projectId, Role = role.Value, AddedBy = by, AddedAt = DateTimeOffset.UtcNow });
        }
        else if (existing.Role == role.Value)
        {
            return;
        }
        else
        {
            existing.Role = role.Value;
        }

        await _db.SaveChangesAsync().ConfigureAwait(false);
        await AuditAsync(by, $"made {name} {Permissions.Name(role.Value)} of {project}").ConfigureAwait(false);
    }

    /// <summary>Makes a user server admin or takes it back; the last server admin stays.</summary>
    public async Task<AccountResult> SetServerAdminAsync(WebUser user, bool serverAdmin, string by)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = await _users.IsInRoleAsync(user, WebDb.ServerAdminRole).ConfigureAwait(false);
        if (now == serverAdmin)
        {
            return new AccountResult(true, null);
        }

        if (!serverAdmin && (await _users.GetUsersInRoleAsync(WebDb.ServerAdminRole).ConfigureAwait(false)).Count <= 1)
        {
            return AccountResult.Fail("The last server admin stays server admin.");
        }

        var result = serverAdmin
            ? await _users.AddToRoleAsync(user, WebDb.ServerAdminRole).ConfigureAwait(false)
            : await _users.RemoveFromRoleAsync(user, WebDb.ServerAdminRole).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return AccountResult.Fail(Describe(result));
        }

        await _users.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        await AuditAsync(by, serverAdmin ? $"made {user.UserName} server admin" : $"took server admin from {user.UserName}").ConfigureAwait(false);
        return new AccountResult(true, null);
    }

    /// <summary>Locks a user out until unlocked, or unlocks.</summary>
    public async Task SetLockedAsync(WebUser user, bool locked, string by)
    {
        ArgumentNullException.ThrowIfNull(user);
        await _users.SetLockoutEnabledAsync(user, true).ConfigureAwait(false);
        await _users.SetLockoutEndDateAsync(user, locked ? DateTimeOffset.MaxValue : null).ConfigureAwait(false);
        await _users.ResetAccessFailedCountAsync(user).ConfigureAwait(false);
        if (locked)
        {
            await _users.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        }

        await AuditAsync(by, locked ? $"locked {user.UserName}" : $"unlocked {user.UserName}").ConfigureAwait(false);
    }

    /// <summary>Writes one line to the audit log.</summary>
    public async Task AuditAsync(string who, string what)
    {
        _db.AuditEntries.Add(new AuditEntry { At = DateTimeOffset.UtcNow, Who = who, What = what });
        await _db.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <summary>The user name of a signed-in principal.</summary>
    public static string NameOf(ClaimsPrincipal principal) => principal?.Identity?.Name ?? "";

    private static WebUser NewUser(string userName, string displayName, string? companyId, string by) => new()
    {
        UserName = userName.Trim(),
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? userName.Trim() : displayName.Trim(),
        CompanyId = string.IsNullOrWhiteSpace(companyId) ? null : companyId.Trim(),
        CreatedBy = by,
        CreatedAt = DateTimeOffset.UtcNow,
        LockoutEnabled = true,
    };

    private static string Describe(IdentityResult result) => string.Join(" ", result.Errors.Select(e => e.Description));
}
