using Yade.Web.Data;

namespace Yade.Web.Services;

/// <summary>The project chosen in the header, kept in a cookie; only projects the person may see count.</summary>
public static class CurrentProject
{
    public const string CookieName = "yade-project";

    /// <summary>The chosen project among the visible ones, else the first visible one, else null.</summary>
    public static WebProject? Pick(HttpContext? context, IReadOnlyList<WebProject> visible)
    {
        ArgumentNullException.ThrowIfNull(visible);
        var name = context?.Request.Cookies[CookieName];
        return visible.FirstOrDefault(p => p.Name == name) ?? (visible.Count > 0 ? visible[0] : null);
    }
}

/// <summary><c>yade-web reset-admin [user]</c> inside the container (design D7): a one-time password for a server admin,
/// for when the last one cannot sign in any more. Needs access to the Docker host, so it is the emergency way.</summary>
public static class ResetAdmin
{
    public static async Task<int> RunAsync(IServiceProvider services, string? userName, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(output);
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<WebUser>>();
        var admins = await users.GetUsersInRoleAsync(WebDb.ServerAdminRole).ConfigureAwait(false);
        WebUser? user;
        if (string.IsNullOrWhiteSpace(userName))
        {
            if (admins.Count != 1)
            {
                await output.WriteLineAsync(admins.Count == 0
                    ? "There is no server admin yet; open the web page to create the first one."
                    : "There are several server admins; name one: yade-web reset-admin <user>").ConfigureAwait(false);
                return 2;
            }

            user = admins[0];
        }
        else
        {
            user = admins.FirstOrDefault(a => string.Equals(a.UserName, userName, StringComparison.OrdinalIgnoreCase));
            if (user is null)
            {
                await output.WriteLineAsync($"{userName} is no server admin.").ConfigureAwait(false);
                return 2;
            }
        }

        var result = await scope.ServiceProvider.GetRequiredService<AccountService>().ResetPasswordAsync(user, "reset-admin in the container").ConfigureAwait(false);
        if (!result.Ok)
        {
            await output.WriteLineAsync(result.Error).ConfigureAwait(false);
            return 1;
        }

        await output.WriteLineAsync($"One-time password for {user.UserName}: {result.OneTimePassword}").ConfigureAwait(false);
        await output.WriteLineAsync("Sign in with it; YADE asks for a new password right away.").ConfigureAwait(false);
        return 0;
    }
}
