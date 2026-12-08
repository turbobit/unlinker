using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Unlinker;

internal static class Elevation
{
    private const int TokenElevation = 20;
    private const int OperationCancelled = 1223;
    private const int AccessDeniedHResult = unchecked((int)0x80070005);

    internal static bool IsElevated
    {
        get
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
            if (!GetTokenInformation(identity.AccessToken, TokenElevation, out int elevated, sizeof(int), out _))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            return elevated != 0;
        }
    }

    internal static Process Start(string[] arguments)
    {
        if (!Environment.UserInteractive)
            throw new InvalidOperationException("이 세션에서는 UAC를 표시할 수 없습니다. 관리자 권한 터미널에서 실행하세요.");

        string executable = Environment.ProcessPath
            ?? throw new InvalidOperationException("실행 파일 경로를 확인할 수 없습니다.");
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = true,
            Verb = "runas"
        };
        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);

        try
        {
            return Process.Start(info)
                ?? throw new InvalidOperationException("관리자 권한 프로세스를 시작할 수 없습니다.");
        }
        catch (Win32Exception error) when (error.NativeErrorCode == OperationCancelled)
        {
            throw new InvalidOperationException("관리자 권한 요청을 취소했습니다.", error);
        }
    }

    internal static string DescribeError(Exception error) =>
        HasAccessError(error) && !IsElevated
            ? $"{error.Message}\n관리자 권한으로 다시 실행해 보세요."
            : error.Message;

    private static bool HasAccessError(Exception? error)
    {
        while (error is not null)
        {
            if (error is UnauthorizedAccessException or Win32Exception { NativeErrorCode: 5 or 740 }
                || error.HResult == AccessDeniedHResult)
                return true;
            error = error.InnerException;
        }

        return false;
    }

    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int informationClass,
        out int information, int informationLength, out int returnedLength);
}
