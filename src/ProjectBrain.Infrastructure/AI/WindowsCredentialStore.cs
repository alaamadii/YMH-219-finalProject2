using System.ComponentModel;
using System.Runtime.InteropServices;
using ProjectBrain.Application.AI;

namespace ProjectBrain.Infrastructure.AI;

/// <summary>Stores the OpenAI credential in the current user's Windows Credential Manager vault.</summary>
public sealed class WindowsCredentialStore : IAiCredentialStore
{
    private const string DefaultTargetName = "ProjectBrainLite/OpenAI";
    private const int ErrorNotFound = 1168;
    private const int MaximumCredentialBytes = 2_560;
    private readonly string _targetName;

    public WindowsCredentialStore(string targetName = DefaultTargetName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        if (targetName.Length > 256) throw new ArgumentOutOfRangeException(nameof(targetName));
        _targetName = targetName;
    }

    public ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureWindows();
        if (!NativeMethods.CredRead(_targetName, CredentialType.Generic, 0, out var pointer))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == ErrorNotFound) return ValueTask.FromResult<string?>(null);
            throw new Win32Exception(error, "The protected credential could not be read.");
        }

        try
        {
            var credential = Marshal.PtrToStructure<NativeCredential>(pointer);
            if (credential.CredentialBlobSize == 0) return ValueTask.FromResult<string?>(string.Empty);
            var value = Marshal.PtrToStringUni(
                credential.CredentialBlob,
                checked((int)credential.CredentialBlobSize / sizeof(char)));
            return ValueTask.FromResult<string?>(value);
        }
        finally
        {
            NativeMethods.CredFree(pointer);
        }
    }

    public ValueTask SaveAsync(string credential, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(credential);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureWindows();
        var bytes = checked(credential.Length * sizeof(char));
        if (bytes > MaximumCredentialBytes)
            throw new ArgumentOutOfRangeException(nameof(credential), "The credential is too long for Windows Credential Manager.");

        var blob = Marshal.StringToCoTaskMemUni(credential);
        var target = Marshal.StringToCoTaskMemUni(_targetName);
        var userName = Marshal.StringToCoTaskMemUni(Environment.UserName);
        try
        {
            var native = new NativeCredential
            {
                Type = CredentialType.Generic,
                TargetName = target,
                CredentialBlobSize = (uint)bytes,
                CredentialBlob = blob,
                Persist = CredentialPersistence.LocalMachine,
                UserName = userName
            };
            if (!NativeMethods.CredWrite(ref native, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "The protected credential could not be saved.");
            return ValueTask.CompletedTask;
        }
        finally
        {
            Marshal.ZeroFreeCoTaskMemUnicode(blob);
            Marshal.FreeCoTaskMem(target);
            Marshal.FreeCoTaskMem(userName);
        }
    }

    public ValueTask DeleteAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureWindows();
        if (!NativeMethods.CredDelete(_targetName, CredentialType.Generic, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != ErrorNotFound)
                throw new Win32Exception(error, "The protected credential could not be deleted.");
        }
        return ValueTask.CompletedTask;
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows Credential Manager is available only on Windows.");
    }

    private enum CredentialType : uint
    {
        Generic = 1
    }

    private enum CredentialPersistence : uint
    {
        LocalMachine = 2
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeCredential
    {
        public uint Flags;
        public CredentialType Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public CredentialPersistence Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    private static class NativeMethods
    {
#pragma warning disable SYSLIB1054 // Windows Credential Manager uses a native CREDENTIAL struct.
        [DllImport("advapi32.dll", EntryPoint = "CredReadW", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CredRead(
            string target,
            CredentialType type,
            uint flags,
            out IntPtr credential);

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CredWrite(ref NativeCredential credential, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CredDelete(string target, CredentialType type, uint flags);

        [DllImport("advapi32.dll")]
        public static extern void CredFree(IntPtr buffer);
#pragma warning restore SYSLIB1054
    }
}
