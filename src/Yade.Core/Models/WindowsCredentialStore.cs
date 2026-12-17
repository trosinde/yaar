using System.ComponentModel;
using System.Runtime.InteropServices;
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

/// <summary>Windows Credential Manager, generic credential of the current user.</summary>
public sealed class WindowsCredentialStore : IKeyStore
{
    private const uint TypeGeneric = 1;
    private const uint PersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>Target name of the key of an environment variable, e.g. <c>yade/YADE_API_KEY</c>.</summary>
    public static string Target(string variable) => "yade/" + variable;

    public string? Read(string target)
    {
        EnsureWindows();
        if (!CredRead(target, TypeGeneric, 0, out var handle))
        {
            var error = Marshal.GetLastWin32Error();
            return error == ErrorNotFound ? null : throw new Win32Exception(error);
        }

        try
        {
            var credential = Marshal.PtrToStructure<Credential>(handle);
            return credential.CredentialBlobSize == 0
                ? null
                : Encoding.Unicode.GetString(ReadBlob(credential));
        }
        finally
        {
            CredFree(handle);
        }
    }

    public void Write(string target, string secret)
    {
        EnsureWindows();
        var blob = Encoding.Unicode.GetBytes(secret);
        var pin = GCHandle.Alloc(blob, GCHandleType.Pinned);
        try
        {
            var credential = new Credential
            {
                Type = TypeGeneric,
                TargetName = target,
                UserName = "yade",
                CredentialBlobSize = (uint)blob.Length,
                CredentialBlob = pin.AddrOfPinnedObject(),
                Persist = PersistLocalMachine,
            };
            if (!CredWrite(ref credential, 0))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            Array.Clear(blob);
            pin.Free();
        }
    }

    public bool Delete(string target)
    {
        EnsureWindows();
        if (CredDelete(target, TypeGeneric, 0))
        {
            return true;
        }

        var error = Marshal.GetLastWin32Error();
        if (error != ErrorNotFound)
        {
            throw new Win32Exception(error);
        }

        return false;
    }

    private static byte[] ReadBlob(Credential credential)
    {
        var bytes = new byte[credential.CredentialBlobSize];
        Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
        return bytes;
    }

    private static void EnsureWindows()
    {
        if (!IsSupported)
        {
            throw new PlatformNotSupportedException("the credential store is only available on Windows");
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public long LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias;
        public string UserName;
    }

#pragma warning disable SYSLIB1054 // The struct has string fields; LibraryImport would need unsafe code.
    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll", SetLastError = false)]
    private static extern void CredFree(IntPtr buffer);
#pragma warning restore SYSLIB1054
}
