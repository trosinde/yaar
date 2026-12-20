using Microsoft.AspNetCore.DataProtection;

namespace Yaar.Web.Services;

/// <summary>Encrypts access tokens and API keys before they go to the database (design D4), with the Data Protection keys
/// of the data volume. Without those keys the stored secrets cannot be read any more.</summary>
public sealed class SecretBox(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = (provider ?? throw new ArgumentNullException(nameof(provider))).CreateProtector("Yaar.Web.Secrets");

    public string Protect(string secret)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        return _protector.Protect(secret);
    }

    /// <summary>The secret, or empty when nothing is stored.</summary>
    public string Unprotect(string? stored) => string.IsNullOrEmpty(stored) ? "" : _protector.Unprotect(stored);
}
