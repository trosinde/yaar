using System.Security.Cryptography;
using System.Text;

namespace Yade.Core.Models;

/// <summary>Place for the API key besides the environment (design D6).</summary>
public interface IKeyStore
{
    string? Read(string target);

    void Write(string target, string secret);

    /// <summary>Removes the entry; false when there was none.</summary>
    bool Delete(string target);
}

/// <summary>
/// Key file below the local application data folder, encrypted with the Windows data protection API for the
/// current user (DPAPI). Only the same Windows user on the same machine can read it.
/// </summary>
public sealed class ProtectedKeyStore(string? folder = null) : IKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("yade-api-key");

    private readonly string _folder = folder
        ?? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", "keys");

    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>Target name of the key of an environment variable, e.g. <c>yade/YADE_API_KEY</c>.</summary>
    public static string Target(string variable) => "yade/" + variable;

    public string? Read(string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw NotWindows();
        }

        var file = FileOf(target);
        if (!File.Exists(file))
        {
            return null;
        }

        var plain = ProtectedData.Unprotect(File.ReadAllBytes(file), Entropy, DataProtectionScope.CurrentUser);
        try
        {
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            Array.Clear(plain);
        }
    }

    public void Write(string target, string secret)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw NotWindows();
        }

        var plain = Encoding.UTF8.GetBytes(secret);
        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(FileOf(target), ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser));
        }
        finally
        {
            Array.Clear(plain);
        }
    }

    public bool Delete(string target)
    {
        if (!IsSupported)
        {
            throw NotWindows();
        }

        var file = FileOf(target);
        if (!File.Exists(file))
        {
            return false;
        }

        File.Delete(file);
        return true;
    }

    private string FileOf(string target)
    {
        var name = new string([.. target.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);
        return Path.Join(_folder, name + ".key");
    }

    private static PlatformNotSupportedException NotWindows() =>
        new("the credential store is only available on Windows");
}
