using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Yaar.Web.Services;

/// <summary>Signs what an admin confirmed before paid work starts (change add-web-cost-estimate, design D3): project, kind,
/// the sorted selection and the person, valid for <see cref="Lifetime"/>. "Start" queues only when the signature fits the
/// request; no state per person is kept on the server.</summary>
public sealed class Confirmations(IDataProtectionProvider provider, TimeProvider time)
{
    /// <summary>How long a shown estimate can be started.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("Yaar.Web.Confirmations.v1").ToTimeLimitedDataProtector();

    /// <summary>The token of a shown estimate.</summary>
    public string Sign(int projectId, string kind, IEnumerable<string> selection, string userId) =>
        _protector.Protect(Payload(projectId, kind, selection, userId), time.GetUtcNow().Add(Lifetime));

    /// <summary>True when <paramref name="token"/> was signed for exactly this project, kind, selection and person and has not
    /// expired.</summary>
    public bool Verify(string? token, int projectId, string kind, IEnumerable<string> selection, string userId)
    {
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        try
        {
            var payload = _protector.Unprotect(token, out var expires);
            return expires > time.GetUtcNow() && string.Equals(payload, Payload(projectId, kind, selection, userId), StringComparison.Ordinal);
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Payload(int projectId, string kind, IEnumerable<string> selection, string userId)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return string.Join('\n', new[] { projectId.ToString(System.Globalization.CultureInfo.InvariantCulture), kind, userId }
            .Concat(selection.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)));
    }
}
