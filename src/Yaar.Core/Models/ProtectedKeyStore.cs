using System.Security.Cryptography;
using System.Text;

namespace Yaar.Core.Models;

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
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("yaar-api-key");
    private static readonly byte[] FormerEntropy = Encoding.UTF8.GetBytes("yade-api-key");

    private readonly string _folder = folder
        ?? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "keys");

    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>Target name of the key of an environment variable, e.g. <c>yaar/YAAR_API_KEY</c>.</summary>
    public static string Target(string variable) => "yaar/" + variable;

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

    /// <summary>Makes the keys YADE stored in this folder readable for YAAR: same key, new file name and protection
    /// (decision 94). A key this user cannot read throws and stays as it is.</summary>
    public void AdoptFormer()
    {
        if (!OperatingSystem.IsWindows() || !Directory.Exists(_folder))
        {
            return;
        }

        const string former = "yade_";
        foreach (var file in Directory.GetFiles(_folder, former + "*.key"))
        {
            var target = Path.Join(_folder, "yaar_" + Path.GetFileName(file)[former.Length..]);
            if (!File.Exists(target))
            {
                var plain = ProtectedData.Unprotect(File.ReadAllBytes(file), FormerEntropy, DataProtectionScope.CurrentUser);
                try
                {
                    File.WriteAllBytes(target, ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser));
                }
                finally
                {
                    Array.Clear(plain);
                }
            }

            File.Delete(file);
        }
    }

    private string FileOf(string target)
    {
        var name = new string([.. target.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);
        return Path.Join(_folder, name + ".key");
    }

    private static PlatformNotSupportedException NotWindows() =>
        new("the credential store is only available on Windows");
}
