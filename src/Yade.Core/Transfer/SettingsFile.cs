using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Yade.Core.Transfer;

/// <summary>Why a settings file cannot be read.</summary>
public enum SettingsFileProblem
{
    /// <summary>No YADE settings file, or cut off before the end of its header.</summary>
    NotASettingsFile,

    /// <summary>Written by a newer YADE.</summary>
    NewerVersion,

    /// <summary>Larger than any export, or with encryption parameters outside the allowed range.</summary>
    NotAllowed,

    Expired,

    /// <summary>Exported in the future: a clock is wrong.</summary>
    Clock,

    /// <summary>Wrong password, or the file was changed or damaged; the two cannot be told apart.</summary>
    WrongPasswordOrDamaged,
}

/// <summary>A settings file that cannot be read, with a message for the user.</summary>
public sealed class SettingsFileException : InvalidOperationException
{
    public SettingsFileException()
    {
    }

    public SettingsFileException(string message)
        : base(message)
    {
    }

    public SettingsFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public SettingsFileException(SettingsFileProblem problem, string message)
        : base(message) => Problem = problem;

    public SettingsFileProblem Problem { get; }
}

/// <summary>The part of a settings file that can be read without the password: when it was written and until when it is
/// valid. It is authenticated together with the content, so a changed date is found out once the password is there.</summary>
public sealed record SettingsFileHeader(DateTimeOffset Created, DateTimeOffset? Expires);

/// <summary>The encrypted container of the settings export (change add-settings-transfer, design D2 to D4). It knows nothing
/// about settings. AES-256-GCM with the header as associated data; the key comes from the password with PBKDF2-HMAC-SHA256
/// over a random salt, then HKDF with the fixed label of YADE. Everything from the .NET class library.</summary>
public static class SettingsFile
{
    public const string Extension = ".yade-settings";
    public const int MinPasswordLength = 12;
    public const int MaxFileSize = 5 * 1024 * 1024;
    public const int Iterations = 600_000;

    /// <summary>How long an export with the API key can be imported, and the default without it.</summary>
    public static readonly TimeSpan Validity = TimeSpan.FromHours(24);

    private const int MaxIterations = 5_000_000;
    private const ushort Version = 1;
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    // magic 8, version 2, iterations 4, salt 16, nonce 12, created 8, expires 8 (0: no expiry)
    private const int SaltAt = 14;
    private const int NonceAt = SaltAt + SaltSize;
    private const int CreatedAt = NonceAt + NonceSize;
    private const int ExpiresAt = CreatedAt + 8;
    private const int HeaderSize = ExpiresAt + 8;

    /// <summary>A clock may be a little ahead of the computer that wrote the file.</summary>
    private static readonly TimeSpan _clockTolerance = TimeSpan.FromMinutes(10);

    /// <summary>Ties the key to this kind of file. Public on purpose, like all of YADE: it is no secret and protects
    /// nothing by itself (design D3).</summary>
    private static readonly byte[] _label = "yade-settings-v1"u8.ToArray();

    private static ReadOnlySpan<byte> Magic => "YADE-SET"u8;

    /// <summary>The system can encrypt; without it export and import are not offered.</summary>
    public static bool IsSupported => AesGcm.IsSupported;

    /// <summary>A password of 20 characters without ones that look alike (about 115 bits).</summary>
    public static string NewPassword() => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789", 20);

    /// <summary>Encrypts <paramref name="content"/>; <paramref name="expires"/> null writes a file without expiry.</summary>
    public static byte[] Write(ReadOnlySpan<byte> content, string password, DateTimeOffset now, DateTimeOffset? expires)
    {
        CheckPassword(password);
        var file = new byte[HeaderSize + content.Length + TagSize];
        var header = file.AsSpan(0, HeaderSize);
        Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[8..], Version);
        BinaryPrimitives.WriteInt32LittleEndian(header[10..], Iterations);
        RandomNumberGenerator.Fill(header.Slice(SaltAt, SaltSize + NonceSize));
        BinaryPrimitives.WriteInt64LittleEndian(header[CreatedAt..], now.ToUnixTimeSeconds());
        BinaryPrimitives.WriteInt64LittleEndian(header[ExpiresAt..], expires?.ToUnixTimeSeconds() ?? 0);
        var key = DeriveKey(password, header.Slice(SaltAt, SaltSize), Iterations);
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(header.Slice(NonceAt, NonceSize), content, file.AsSpan(HeaderSize, content.Length), file.AsSpan(HeaderSize + content.Length), header);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        return file;
    }

    /// <summary>Reads the header and checks everything that can be checked without the password: kind of file, version,
    /// limits, clock and expiry. Throws <see cref="SettingsFileException"/>.</summary>
    public static SettingsFileHeader Check(ReadOnlySpan<byte> file, DateTimeOffset now)
    {
        var header = Header(file);
        if (header.Created > now + _clockTolerance)
        {
            throw new SettingsFileException(SettingsFileProblem.Clock,
                "The file was exported in the future. Check the clock of this computer, or export the settings again.");
        }

        if (header.Expires is { } expires && expires <= now)
        {
            throw new SettingsFileException(SettingsFileProblem.Expired, "The file has expired.");
        }

        return header;
    }

    /// <summary>The header alone, without looking at clock and expiry.</summary>
    public static SettingsFileHeader Header(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderSize + TagSize || !file[..8].SequenceEqual(Magic))
        {
            throw new SettingsFileException(SettingsFileProblem.NotASettingsFile, "This is no YADE settings file, or it is incomplete.");
        }

        if (BinaryPrimitives.ReadUInt16LittleEndian(file[8..]) != Version)
        {
            throw new SettingsFileException(SettingsFileProblem.NewerVersion, "This file needs a newer YADE.");
        }

        var created = BinaryPrimitives.ReadInt64LittleEndian(file[CreatedAt..]);
        var expires = BinaryPrimitives.ReadInt64LittleEndian(file[ExpiresAt..]);
        var last = DateTimeOffset.MaxValue.ToUnixTimeSeconds();
        if (file.Length > MaxFileSize || BinaryPrimitives.ReadInt32LittleEndian(file[10..]) is < Iterations or > MaxIterations
            || created < 0 || created > last || expires < 0 || expires > last)
        {
            throw new SettingsFileException(SettingsFileProblem.NotAllowed, "This file is not valid: its size or its encryption parameters are out of range.");
        }

        return new SettingsFileHeader(DateTimeOffset.FromUnixTimeSeconds(created), expires == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(expires));
    }

    /// <summary>Checks the file as <see cref="Check"/> does and decrypts it. The caller clears the content.</summary>
    public static byte[] Read(ReadOnlySpan<byte> file, string password, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(password);
        Check(file, now);
        var header = file[..HeaderSize];
        var content = new byte[file.Length - HeaderSize - TagSize];
        var key = DeriveKey(password, header.Slice(SaltAt, SaltSize), BinaryPrimitives.ReadInt32LittleEndian(header[10..]));
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(header.Slice(NonceAt, NonceSize), file.Slice(HeaderSize, content.Length), file[^TagSize..], content, header);
            return content;
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new SettingsFileException(SettingsFileProblem.WrongPasswordOrDamaged, "Wrong password or damaged file.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>Throws <see cref="ArgumentException"/> for a password that is too short.</summary>
    public static void CheckPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length < MinPasswordLength)
        {
            throw new ArgumentException("The password needs at least 12 characters.", nameof(password));
        }
    }

    private static byte[] DeriveKey(string password, ReadOnlySpan<byte> salt, int iterations)
    {
        // The same password typed on another keyboard can use other code points for an umlaut.
        var bytes = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));
        var stretched = Rfc2898DeriveBytes.Pbkdf2(bytes, salt, iterations, HashAlgorithmName.SHA256, KeySize);
        try
        {
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, stretched, KeySize, info: _label);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            CryptographicOperations.ZeroMemory(stretched);
        }
    }
}
