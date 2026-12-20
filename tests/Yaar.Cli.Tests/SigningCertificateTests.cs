using System.Globalization;
using System.Security.Cryptography.X509Certificates;

namespace Yaar.Cli.Tests;

/// <summary>The public part of the signing certificate and the security policy stay together (change finish-yaar-deliverables).</summary>
public class SigningCertificateTests
{
    private static readonly string Root = FindRoot();

    [Fact]
    public void The_signing_certificate_is_called_YAAR()
    {
        using var certificate = Load();

        Assert.Equal("CN=YAAR", certificate.Subject);
    }

    [Fact]
    public void The_security_policy_names_subject_thumbprint_and_last_day_of_the_certificate()
    {
        using var certificate = Load();
        var policy = File.ReadAllText(Path.Join(Root, "SECURITY.md"));
        var row = policy.Split('\n').FirstOrDefault(l => l.Contains(certificate.Thumbprint, StringComparison.OrdinalIgnoreCase));

        Assert.True(row is not null, $"SECURITY.md does not name the thumbprint {certificate.Thumbprint} of build/signing/Yaar.cer.");
        Assert.Contains(certificate.Subject, row, StringComparison.Ordinal);
        Assert.Contains(certificate.NotAfter.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), row, StringComparison.Ordinal);
    }

    private static X509Certificate2 Load() => X509CertificateLoader.LoadCertificateFromFile(Path.Join(Root, "build", "signing", "Yaar.cer"));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
