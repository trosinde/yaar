using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Yade.Web.Data;

namespace Yade.Web.Services;

/// <summary>Adds the mark "must change password" to the sign-in cookie, so the gate needs no database read.</summary>
public sealed class WebClaimsFactory(UserManager<WebUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<WebUser, IdentityRole>(users, roles, options)
{
    public const string MustChangeClaim = "yade:must-change-password";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(WebUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var identity = await base.GenerateClaimsAsync(user).ConfigureAwait(false);
        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(MustChangeClaim, "1"));
        }

        return identity;
    }
}

/// <summary>Remembers that the server has users, so the first-start gate reads the database only until then.</summary>
public sealed class SetupState
{
    private volatile bool _hasUsers;

    public bool HasUsers => _hasUsers;

    public void MarkHasUsers() => _hasUsers = true;
}

/// <summary>Two gates before every page (design D7): while no user exists everything leads to the first start, and a user
/// with a one-time password sees only "Change password".</summary>
public static class WebGates
{
    public const string SetupPath = "/setup";
    public const string PasswordPath = "/account/password";

    public static bool IsAsset(PathString path) =>
        path.StartsWithSegments("/_framework") || path.StartsWithSegments("/_content") || path.StartsWithSegments("/health")
        || Path.HasExtension(path.Value);

    public static async Task RunAsync(HttpContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var path = context.Request.Path;
        if (IsAsset(path))
        {
            await next().ConfigureAwait(false);
            return;
        }

        var state = context.RequestServices.GetRequiredService<SetupState>();
        if (!state.HasUsers)
        {
            var accounts = context.RequestServices.GetRequiredService<AccountService>();
            if (await accounts.AnyUserAsync().ConfigureAwait(false))
            {
                state.MarkHasUsers();
            }
            else if (!path.StartsWithSegments(SetupPath))
            {
                context.Response.Redirect(SetupPath);
                return;
            }
        }

        if (context.User.HasClaim(WebClaimsFactory.MustChangeClaim, "1")
            && !path.StartsWithSegments(PasswordPath) && !path.StartsWithSegments("/logout"))
        {
            context.Response.Redirect(PasswordPath);
            return;
        }

        await next().ConfigureAwait(false);
    }
}
