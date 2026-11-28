using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Wipriss.ProcessTools;

/// <summary>Details about one process that the snapshot doesn't include. Read-only access only.</summary>
public static class ProcessQuery
{
    internal const int PROCESS_TERMINATE = 0x0001;
    internal const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int ProcessCommandLineInformation = 60;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const int StatusBufferTooSmall = unchecked((int)0xC0000023);
    private const int StatusBufferOverflow = unchecked((int)0x80000005);

    /// <summary>The Windows session of this app: the signed-in user's desktop.</summary>
    public static int CurrentSessionId { get; } = SessionOf(Environment.ProcessId);

    public static int SessionOf(int pid) => ProcessIdToSessionId((uint)pid, out uint session) ? (int)session : -1;

    /// <summary>Full path of the program file, or null when Windows won't say (protected processes).</summary>
    public static string? ImagePath(int pid)
    {
        using var handle = Open(pid, PROCESS_QUERY_LIMITED_INFORMATION);
        if (handle.IsInvalid) return null;

        var chars = new char[1024];
        int length = chars.Length;
        return QueryFullProcessImageNameW(handle, 0, chars, ref length) ? new string(chars, 0, length) : null;
    }

    /// <summary>The command line the process was started with, or null if it can't be read.</summary>
    public static string? CommandLine(int pid)
    {
        using var handle = Open(pid, PROCESS_QUERY_LIMITED_INFORMATION);
        if (handle.IsInvalid) return null;

        int size = 2048;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int status = NtQueryInformationProcess(handle, ProcessCommandLineInformation, buffer, size, out int needed);
                if (status is StatusInfoLengthMismatch or StatusBufferTooSmall or StatusBufferOverflow)
                {
                    size = Math.Max(size * 2, needed);
                    continue;
                }

                if (status < 0) return null;
                // The buffer starts with a UNICODE_STRING that points into the same buffer.
                var text = Marshal.PtrToStructure<UnicodeString>(buffer);
                return text.Buffer == IntPtr.Zero ? "" : Marshal.PtrToStringUni(text.Buffer, text.Length / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return null;
    }

    /// <summary>
    /// The folder the process works in ("npm run dev" started in a project: the project's folder), or null.
    /// Read from the process's own parameter block, read-only; only for 64-bit processes of this user.
    /// </summary>
    public static string? CurrentDirectory(int pid)
    {
        if (!Environment.Is64BitProcess) return null;
        using var handle = Open(pid, PROCESS_QUERY_INFORMATION | PROCESS_VM_READ);
        if (handle.IsInvalid) return null;
        // A 32-bit process keeps its parameters in its own 32-bit layout: skip it rather than guess.
        if (!IsWow64Process(handle, out bool wow64) || wow64) return null;

        var info = new ProcessBasicInformation();
        if (NtQueryInformationProcess(handle, ProcessBasicInformationClass, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _) < 0
            || info.PebBaseAddress == IntPtr.Zero)
            return null;

        // PEB.ProcessParameters at 0x20; RTL_USER_PROCESS_PARAMETERS.CurrentDirectory.DosPath at 0x38 (x64).
        if (!ReadPointer(handle, info.PebBaseAddress + 0x20, out IntPtr parameters) || parameters == IntPtr.Zero) return null;
        var text = new byte[16];
        if (!ReadProcessMemory(handle, parameters + 0x38, text, text.Length, out nint got) || got != text.Length) return null;
        int length = BitConverter.ToUInt16(text, 0);
        IntPtr buffer = (IntPtr)BitConverter.ToInt64(text, 8);
        if (length is 0 or > 2 * 1024 || (length & 1) != 0 || buffer == IntPtr.Zero) return null;

        var chars = new byte[length];
        if (!ReadProcessMemory(handle, buffer, chars, length, out got) || got != length) return null;
        string path = System.Text.Encoding.Unicode.GetString(chars).TrimEnd('\\');
        return Path.IsPathFullyQualified(path + "\\") ? path : null;
    }

    /// <summary>
    /// The first of these variable names set in the process's environment ("CLAUDECODE": started by Claude Code;
    /// children inherit it, so it holds even when the shell in between is gone), or null. Only names are looked at:
    /// the values (which may hold tokens) are not kept, logged or returned. 64-bit processes of this user only.
    /// </summary>
    public static string? EnvironmentName(int pid, IReadOnlyList<string> names)
    {
        if (!Environment.Is64BitProcess) return null;
        using var handle = Open(pid, PROCESS_QUERY_INFORMATION | PROCESS_VM_READ);
        if (handle.IsInvalid || !IsWow64Process(handle, out bool wow64) || wow64) return null;

        var info = new ProcessBasicInformation();
        if (NtQueryInformationProcess(handle, ProcessBasicInformationClass, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _) < 0
            || info.PebBaseAddress == IntPtr.Zero)
            return null;
        // RTL_USER_PROCESS_PARAMETERS (x64): Environment at 0x80, EnvironmentSize at 0x3F0 (Windows 10 and later).
        if (!ReadPointer(handle, info.PebBaseAddress + 0x20, out IntPtr parameters) || parameters == IntPtr.Zero) return null;
        if (!ReadPointer(handle, parameters + 0x80, out IntPtr block) || block == IntPtr.Zero) return null;
        if (!ReadPointer(handle, parameters + 0x3F0, out IntPtr sizeValue)) return null;
        long size = sizeValue.ToInt64();
        if (size is <= 0 or > 512 * 1024) return null;

        var bytes = new byte[size];
        if (!ReadProcessMemory(handle, block, bytes, (nint)size, out nint got) || got <= 0) return null;
        string env = System.Text.Encoding.Unicode.GetString(bytes, 0, (int)got & ~1);
        foreach (string name in names)
            if (env.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase) || env.Contains("\0" + name + "=", StringComparison.OrdinalIgnoreCase))
                return name;
        return null;
    }

    private static bool ReadPointer(SafeProcessHandle handle, IntPtr at, out IntPtr value)
    {
        var bytes = new byte[8];
        bool ok = ReadProcessMemory(handle, at, bytes, 8, out nint got) && got == 8;
        value = ok ? (IntPtr)BitConverter.ToInt64(bytes, 0) : IntPtr.Zero;
        return ok;
    }

    private const int PROCESS_QUERY_INFORMATION = 0x0400, PROCESS_VM_READ = 0x0010;
    private const int ProcessBasicInformationClass = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr ExitStatus;
        public IntPtr PebBaseAddress;
        public IntPtr AffinityMask;
        public IntPtr BasePriority;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll", EntryPoint = "NtQueryInformationProcess")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int infoClass, ref ProcessBasicInformation info, int length, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(SafeProcessHandle process, IntPtr address, byte[] buffer, nint size, out nint read);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsWow64Process(SafeProcessHandle process, out bool wow64);

    internal static SafeProcessHandle Open(int pid, int access) => OpenProcess(access, false, pid);

    /// <summary>True if the handle still points at the process that started at this time.</summary>
    internal static bool StartedAt(SafeProcessHandle handle, long createTime) =>
        GetProcessTimes(handle, out long created, out _, out _, out _) && created == createTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, int flags, char[] exeName, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ProcessIdToSessionId(uint processId, out uint sessionId);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int infoClass, IntPtr info, int length, out int returnLength);
}
