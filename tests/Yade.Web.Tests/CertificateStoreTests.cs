using System.Globalization;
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
}
