using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>The results key of a project for the review results API (change add-review-results-sync, design D2): sent as
/// <c>Authorization: Bearer &lt;key&gt;</c>, compared in constant time. No key or a wrong one: 401. A project without a key, or
/// a key of another project: 404, so a wrong key learns nothing about project names.</summary>
public static class ResultsAccess
{
    public static async Task<(WebProject? Project, IResult? Refusal)> CheckAsync(string name, HttpContext context, WebDb db, SecretBox secrets)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(secrets);
        if (context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false; // a manager reads the status code, not an HTML page
        }

        var offered = Offered(context.Request.Headers);
        if (offered is null)
        {
            return (null, Results.Unauthorized());
        }

        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Name == name).ConfigureAwait(false);
        if (project?.ProtectedResultsKey is not { } stored)
        {
            return (null, await KnownKeyAsync(offered, db, secrets).ConfigureAwait(false) ? Results.NotFound() : Results.Unauthorized());
        }

        if (Same(offered, secrets.Unprotect(stored)))
        {
            return (project, null);
        }

        return (null, await KnownKeyAsync(offered, db, secrets).ConfigureAwait(false) ? Results.NotFound() : Results.Unauthorized());
    }

    /// <summary>The bearer key of the request; null without one.</summary>
    public static string? Offered(IHeaderDictionary headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        var authorization = headers.Authorization.ToString();
        return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && authorization[7..].Trim() is { Length: > 0 } key ? key : null;
    }

    private static bool Same(string offered, string stored) =>
        stored.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(offered), Encoding.UTF8.GetBytes(stored));

    /// <summary>The key belongs to some project: then a wrong project name gets 404, not 401.</summary>
    private static async Task<bool> KnownKeyAsync(string offered, WebDb db, SecretBox secrets)
    {
        var keys = await db.Projects.AsNoTracking().Where(p => p.ProtectedResultsKey != null).Select(p => p.ProtectedResultsKey!).ToListAsync().ConfigureAwait(false);
        return keys.Any(k => Same(offered, secrets.Unprotect(k)));
    }
}
