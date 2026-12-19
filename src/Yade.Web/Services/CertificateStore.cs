using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Yade.Web.Services;

/// <summary>The HTTPS certificate of YADE Web (design D5): created once with its own key in the data volume, reused at
/// every start. Kestrel asks <see cref="Current"/> for every connection, so a later import can switch it without a
/// restart. The key never leaves the volume.</summary>
public sealed class CertificateStore : IDisposable
{
    public const string FileName = "yade.pfx";

    private readonly string _folder;
    private readonly X509Certificate2 _current;

    public CertificateStore(string folder, string hostName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        _folder = folder;
        var file = Path.Join(folder, FileName);
        if (!File.Exists(file))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(file, CreateSelfSigned(hostName, DateTimeOffset.UtcNow));
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            Created = true;
        }

        _current = X509CertificateLoader.LoadPkcs12FromFile(file, password: null);
    }

    /// <summary>True when this start created the certificate.</summary>
    public bool Created { get; }

    /// <summary>The certificate in use.</summary>
    public X509Certificate2 Current => _current;

    /// <summary>True when the certificate in use signed itself.</summary>
    public bool SelfSigned => _current.SubjectName.RawData.AsSpan().SequenceEqual(_current.IssuerName.RawData);

    /// <summary>SHA-256 fingerprint as colon-separated hex.</summary>
    public string Fingerprint => string.Join(':', _current.GetCertHash(HashAlgorithmName.SHA256).Select(b => b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));

    public string Folder => _folder;

    /// <summary>A self-signed certificate with RSA 3072 for the host, localhost and 127.0.0.1, valid two years, as PKCS#12
    /// without password.</summary>
    public static byte[] CreateSelfSigned(string hostName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        using var key = RSA.Create(3072);
        var request = new CertificateRequest($"CN={hostName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(hostName);
        if (!string.Equals(hostName, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            names.AddDnsName("localhost");
        }

        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, critical: true));
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(2));
        return certificate.Export(X509ContentType.Pkcs12);
    }

    public void Dispose() => _current.Dispose();
}
