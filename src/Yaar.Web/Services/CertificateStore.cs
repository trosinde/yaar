using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Yaar.Web.Services;

/// <summary>The HTTPS certificate of YAAR Web (design D5): created once with its own key in the data volume, reused at
/// every start. Kestrel asks <see cref="Current"/> for every connection, so a later import can switch it without a
/// restart. The key never leaves the volume.</summary>
public sealed class CertificateStore : IDisposable
{
    public const string FileName = "yaar.pfx";

    public const string ChainFileName = "chain.pem";

    private readonly string _folder;
    private readonly object _lock = new();
    private X509Certificate2 _current;
    private SslStreamCertificateContext _context;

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

        _current = X509CertificateLoader.LoadPkcs12FromFile(file, password: null, X509KeyStorageFlags.Exportable);
        _context = SslStreamCertificateContext.Create(_current, LoadChain(Path.Join(folder, ChainFileName)), offline: true);
    }

    /// <summary>True when this start created the certificate.</summary>
    public bool Created { get; }

    /// <summary>The certificate in use.</summary>
    public X509Certificate2 Current => _current;

    /// <summary>The certificate with its chain for the TLS handshake; Kestrel asks for it on every connection, so an
    /// import takes effect without a restart.</summary>
    public SslStreamCertificateContext Context => _context;

    /// <summary>Names of the certificate in use (subject alternative names, DNS).</summary>
    public IReadOnlyList<string> Names()
    {
        var names = new List<string>();
        foreach (var extension in _current.Extensions.OfType<X509SubjectAlternativeNameExtension>())
        {
            names.AddRange(extension.EnumerateDnsNames());
        }

        return names;
    }

    /// <summary>A signing request (PKCS#10, PEM) for IT with the key of this server, for <paramref name="hostName"/> and
    /// the other names. The key never leaves the data volume.</summary>
    public string SigningRequest(string hostName, IEnumerable<string> otherNames, string? organisation, string? country)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        ArgumentNullException.ThrowIfNull(otherNames);
        using var key = _current.GetRSAPrivateKey() ?? throw new InvalidOperationException("the certificate has no RSA key");
        var subject = new X500DistinguishedNameBuilder();
        if (!string.IsNullOrWhiteSpace(country))
        {
            subject.AddCountryOrRegion(country.Trim());
        }

        if (!string.IsNullOrWhiteSpace(organisation))
        {
            subject.AddOrganizationName(organisation.Trim());
        }

        subject.AddCommonName(hostName.Trim());
        var request = new CertificateRequest(subject.Build(), key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        foreach (var name in new[] { hostName }.Concat(otherNames).Select(n => n.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            names.AddDnsName(name);
        }

        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        return request.CreateSigningRequestPem();
    }

    /// <summary>Takes the certificate IT signed (PEM or DER) and its chain, checks that it belongs to this server's key and
    /// is valid, stores it with the key and switches to it at once. Returns the problem in words, or null.</summary>
    public string? Import(byte[] certificate, byte[]? chain, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        X509Certificate2 signed;
        try
        {
            var text = System.Text.Encoding.ASCII.GetString(certificate);
            signed = text.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal)
                ? X509Certificate2.CreateFromPem(text)
                : X509CertificateLoader.LoadCertificate(certificate);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return "The file is no certificate (PEM or DER).";
        }

        using (signed)
        {
            using var key = _current.GetRSAPrivateKey() ?? throw new InvalidOperationException("the certificate has no RSA key");
            using var publicKey = signed.GetRSAPublicKey();
            if (publicKey is null || !publicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(key.ExportSubjectPublicKeyInfo()))
            {
                return "The certificate does not belong to the key of this server. Send the signing request of this server to IT.";
            }

            if (signed.NotAfter.ToUniversalTime() <= now.UtcDateTime || signed.NotBefore.ToUniversalTime() > now.UtcDateTime)
            {
                return "The certificate is not valid now.";
            }

            X509Certificate2Collection chainCertificates;
            try
            {
                chainCertificates = ReadChain(chain);
            }
            catch (Exception ex) when (ex is CryptographicException or ArgumentException)
            {
                return "The chain is no certificate file (PEM or DER).";
            }

            using var withKey = signed.CopyWithPrivateKey(key);
            var file = Path.Join(_folder, FileName);
            File.WriteAllBytes(file + ".new", withKey.Export(X509ContentType.Pkcs12));
            File.Move(file + ".new", file, overwrite: true);
            File.WriteAllText(Path.Join(_folder, ChainFileName), string.Concat(chainCertificates.Select(c => c.ExportCertificatePem() + "\n")));
            var next = X509CertificateLoader.LoadPkcs12FromFile(file, password: null, X509KeyStorageFlags.Exportable);
            var context = SslStreamCertificateContext.Create(next, chainCertificates, offline: true);
            lock (_lock)
            {
                var old = _current;
                _current = next;
                _context = context;
                old.Dispose();
            }

            return null;
        }
    }

    private static X509Certificate2Collection LoadChain(string file)
    {
        var chain = new X509Certificate2Collection();
        if (File.Exists(file))
        {
            chain.ImportFromPemFile(file);
        }

        return chain;
    }

    private static X509Certificate2Collection ReadChain(byte[]? data)
    {
        var chain = new X509Certificate2Collection();
        if (data is null || data.Length == 0)
        {
            return chain;
        }

        var text = System.Text.Encoding.ASCII.GetString(data);
        if (text.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal))
        {
            chain.ImportFromPem(text);
        }
        else
        {
            chain.Add(X509CertificateLoader.LoadCertificate(data));
        }

        return chain;
    }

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
