using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Unlinker;

internal sealed record CloseResult(FileUser User, string Message, bool Released);

internal static class FileOperations
{
    private const uint DeleteAccess = 0x00010000;
    private const uint ShareReadWriteDelete = 7;
    private const uint OpenExisting = 3;
    private const uint OpenReparsePoint = 0x00200000;
    private const uint QueryLimitedInformation = 0x1000;
    private const uint TerminateAccess = 0x0001;
    private const uint Synchronize = 0x00100000;
    private const uint WaitTimeout = 258;
    private const uint WaitFailed = uint.MaxValue;
    private static readonly uint CurrentSession = ReadCurrentSession();

    internal static string NormalizePath(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (fullPath.StartsWith(@"\\.\", StringComparison.Ordinal)
            || fullPath.StartsWith(@"\\?\", StringComparison.Ordinal)
            || fullPath.AsSpan(Path.GetPathRoot(fullPath)?.Length ?? 0).Contains(':'))
            throw new ArgumentException("탐색기에서 선택할 수 있는 일반 파일 경로를 입력하세요.");

        return fullPath;
    }

    internal static bool IsOperationError(Exception error) =>
        error is IOException or UnauthorizedAccessException or Win32Exception or COMException
            or InvalidOperationException or ArgumentException or System.Security.SecurityException;

    internal static FileAttributes ValidateFile(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("일반 파일 한 개를 선택하세요. 폴더와 재분석 지점은 지원하지 않습니다.");

        return attributes;
    }

    internal static string DescribeDeletion(string path, FileAttributes attributes)
    {
        using SafeFileHandle file = CreateFileW(path, DeleteAccess, ShareReadWriteDelete,
            IntPtr.Zero, OpenExisting, OpenReparsePoint, IntPtr.Zero);
        int error = file.IsInvalid ? Marshal.GetLastWin32Error() : 0;
        return error switch
        {
            0 when attributes.HasFlag(FileAttributes.ReadOnly) => "읽기 전용 속성이 설정되어 있습니다.",
            0 => "삭제 접근을 허용합니다. 목록에 있는 앱도 삭제를 차단하지 않을 수 있습니다.",
            2 or 3 => "파일이 이동되었거나 이미 삭제되었습니다.",
            5 when !Elevation.IsElevated => "삭제 접근이 거부되었습니다. 관리자 권한으로 다시 확인하거나 파일 속성을 확인하세요.",
            5 => "삭제 접근이 거부되었습니다. 권한, 파일 속성 또는 사용 중인 실행 파일을 확인하세요.",
            32 => "공유 위반이 발생했습니다. 파일을 연 프로세스가 삭제 공유를 허용하지 않습니다.",
            33 => "파일 잠금 때문에 삭제 접근이 차단되었습니다.",
            _ => $"삭제 접근을 확인할 수 없습니다. {new Win32Exception(error).Message} (Windows 오류 {error})"
        };
    }

    internal static bool CanClose(FileUser user) =>
        user.Pid > 4 && user.Pid != Environment.ProcessId && user.SessionId == CurrentSession
        && user.Type is AppType.MainWindow or AppType.OtherWindow or AppType.Console;

    internal static CloseResult[] CloseUsers(string path, IEnumerable<FileUser> users, bool force)
    {
        var results = new List<CloseResult>();
        foreach (FileUser user in users.DistinctBy(user => (user.Pid, user.StartTime)))
        {
            try
            {
                var result = CloseUser(path, user, force);
                results.Add(new CloseResult(user, result.Message, result.Released));
            }
            catch (Exception error) when (IsOperationError(error))
            {
                results.Add(new CloseResult(user, Elevation.DescribeError(error), false));
            }
        }

        return results.ToArray();
    }

    private static (string Message, bool Released) CloseUser(string path, FileUser user, bool force)
    {
        ValidateFile(path);
        FileUser? current = RestartManager.FindUsers(path)
            .FirstOrDefault(candidate => candidate.Pid == user.Pid && candidate.StartTime == user.StartTime);
        if (current is null)
            return ("선택한 프로세스가 더 이상 이 파일을 사용하지 않습니다.", true);
        if (!CanClose(current))
            throw new InvalidOperationException("이 프로세스는 Unlinker에서 종료할 수 없습니다.");

        uint access = QueryLimitedInformation | Synchronize;
        if (force)
            access |= TerminateAccess;

        using SafeProcessHandle handle = OpenProcess(access, false, current.Pid);
        if (handle.IsInvalid || !GetProcessTimes(handle, out long creationTime, out _, out _, out _))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        if (creationTime != current.StartTime || WaitForProcess(handle, 0))
            return ("선택한 프로세스가 이미 종료되었습니다.", true);

        if (!IsProcessCritical(handle, out bool critical))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (critical)
            throw new InvalidOperationException("Windows 중요 프로세스는 종료할 수 없습니다.");

        if (force)
        {
            if (!TerminateProcess(handle, 1))
            {
                int error = Marshal.GetLastWin32Error();
                if (!WaitForProcess(handle, 0))
                    throw new Win32Exception(error);
            }
        }
        else
        {
            using Process process = Process.GetProcessById(current.Pid);
            if (!process.CloseMainWindow())
                return ("닫기 요청을 보낼 창이 없습니다. 앱에서 파일을 직접 닫거나 강제 종료를 선택하세요.", false);
        }

        if (WaitForProcess(handle, 4000))
            return (force ? "프로세스를 강제 종료했습니다." : "앱을 종료했습니다.", true);

        return (force ? "강제 종료가 아직 진행 중입니다."
            : "닫기 요청을 보냈습니다. 열린 앱에서 저장 또는 종료 확인을 완료하세요.", false);
    }

    private static bool WaitForProcess(SafeProcessHandle handle, uint milliseconds)
    {
        uint result = WaitForSingleObject(handle, milliseconds);
        if (result == WaitFailed)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return result != WaitTimeout;
    }

    private static uint ReadCurrentSession()
    {
        using Process process = Process.GetCurrentProcess();
        return (uint)process.SessionId;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation,
        out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsProcessCritical(SafeProcessHandle process, [MarshalAs(UnmanagedType.Bool)] out bool critical);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);
}
