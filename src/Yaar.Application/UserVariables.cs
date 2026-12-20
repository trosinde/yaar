using System.Text.RegularExpressions;

namespace Yaar.Application;

/// <summary>Environment variables of the Windows user that YAAR sets for OpenCode (change add-opencode-settings). They reach
/// OpenCode however it is started: every program started after the change sees them. Values stay in Windows; YAAR only
/// remembers the names it set.</summary>
/// <param name="read">Reads a variable of the user.</param>
/// <param name="write">Sets a variable of the user; null removes it.</param>
public sealed partial class UserVariables(Func<string, string?> read, Action<string, string?> write)
{
    private static readonly HashSet<string> Windows = new(StringComparer.OrdinalIgnoreCase)
    {
        "PATH", "PATHEXT", "PSMODULEPATH", "TEMP", "TMP", "COMSPEC", "SYSTEMROOT", "SYSTEMDRIVE", "WINDIR", "OS", "USERNAME", "USERDOMAIN",
        "USERPROFILE", "HOMEDRIVE", "HOMEPATH", "APPDATA", "LOCALAPPDATA", "PROGRAMDATA", "PROGRAMFILES", "PUBLIC", "ALLUSERSPROFILE",
    };

    /// <summary>The variables of the signed-in user. YAAR itself gets the value too, so that an OpenCode it starts sees
    /// it without a new sign-in.</summary>
    public static UserVariables ForCurrentUser() => new(
        name => Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User),
        (name, value) =>
        {
            Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
            Environment.SetEnvironmentVariable(name, value);
        });

    public string? Read(string name) => read(name);

    /// <summary>Why <paramref name="name"/> cannot be set here, or null.</summary>
    public static string? Problem(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        return !Name().IsMatch(name) ? "A name has letters, digits and _ only, and does not start with a digit."
            : Windows.Contains(name) ? $"{name} belongs to Windows and is not changed here."
            : Secret().IsMatch(name) ? $"{name} looks like a password or key. Windows stores variables unencrypted, so YAAR does not set it; sign in inside OpenCode instead."
            : value.Trim().Length == 0 ? "Enter a value, or remove the variable."
            : null;
    }

    public void Set(string name, string value)
    {
        if (Problem(name, value) is { } problem)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        write(name, value.Trim());
    }

    public void Remove(string name) => write(name, null);

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex Name();

    [GeneratedRegex("PASSWORD|PASSWD|SECRET|TOKEN|CREDENTIAL|_PAT$|KEY$", RegexOptions.IgnoreCase)]
    private static partial Regex Secret();
}
