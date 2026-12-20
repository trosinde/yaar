using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Yade.Web.Services;

namespace Yade.Web.Tests;

public sealed class CertificateStoreTests : IDisposable
{
    private readonly string _folder = Path.Join(Path.GetTempPath(), "yade-web-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void First_start_creates_a_self_signed_certificate_for_the_host()
    {
        using var store = new CertificateStore(_folder, "yade.example.local");

        Assert.True(store.Created);
        Assert.True(store.SelfSigned);
        Assert.True(store.Current.HasPrivateKey);
        Assert.Contains("CN=yade.example.local", store.Current.Subject, StringComparison.Ordinal);
        Assert.True(store.Current.NotAfter > DateTime.Now.AddYears(1));
        Assert.True(File.Exists(Path.Join(_folder, CertificateStore.FileName)));
    }

    [Fact]
    public void Later_start_reuses_the_same_certificate()
    {
        string first;
        using (var store = new CertificateStore(_folder, "yade.example.local"))
        {
            first = store.Fingerprint;
        }

        using var again = new CertificateStore(_folder, "another.example.local");

        Assert.False(again.Created);
        Assert.Equal(first, again.Fingerprint);
    }

    [Fact]
    public void Signed_certificate_of_the_signing_request_is_imported_and_used()
    {
        using var store = new CertificateStore(_folder, "yade.example.local");
        var now = DateTimeOffset.UtcNow;
        var pem = store.SigningRequest("yade.example.local", ["alias.example.local"], "Example", "CH");
        Assert.Contains("BEGIN CERTIFICATE REQUEST", pem, StringComparison.Ordinal);
        using var caKey = RSA.Create(2048);
        var caRequest = new CertificateRequest("CN=YADE Test CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var ca = caRequest.CreateSelfSigned(now.AddDays(-1), now.AddYears(5));
        var request = CertificateRequest.LoadSigningRequestPem(pem, HashAlgorithmName.SHA256, CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions, RSASignaturePadding.Pkcs1);
        using var signed = request.Create(ca, now.AddMinutes(-5), now.AddYears(1), [1, 2, 3, 4, 5, 6, 7, 8]);

        var problem = store.Import(Encoding.ASCII.GetBytes(signed.ExportCertificatePem()), Encoding.ASCII.GetBytes(ca.ExportCertificatePem()), now);

        Assert.Null(problem);
        Assert.False(store.SelfSigned);
        Assert.Contains("alias.example.local", store.Names());
        using var again = new CertificateStore(_folder, "other.example.local");
        Assert.Equal(store.Fingerprint, again.Fingerprint);
        Assert.True(again.Current.HasPrivateKey);
    }

    [Fact]
    public void Certificate_of_another_key_is_refused()
    {
        using var store = new CertificateStore(_folder, "yade.example.local");
        using var otherKey = RSA.Create(2048);
        using var other = new CertificateRequest("CN=yade.example.local", otherKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));

        var problem = store.Import(other.RawData, null, DateTimeOffset.UtcNow);

        Assert.Equal("The certificate does not belong to the key of this server. Send the signing request of this server to IT.", problem);
        Assert.True(store.SelfSigned);
        Assert.Equal("The file is no certificate (PEM or DER).", store.Import([1, 2, 3], null, DateTimeOffset.UtcNow));
    }
}
