using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Unlinker;

internal enum AppType
{
    Unknown = 0,
    MainWindow = 1,
    OtherWindow = 2,
    Service = 3,
    Explorer = 4,
    Console = 5,
    Critical = 1000
}

internal sealed record FileUser(int Pid, long StartTime, string Name, AppType Type, uint SessionId)
{
    internal string TypeName => Type switch
    {
        AppType.MainWindow or AppType.OtherWindow => "앱",
        AppType.Console => "콘솔",
        AppType.Service => "서비스",
        AppType.Explorer => "파일 탐색기",
        AppType.Critical => "시스템 중요 프로세스",
        _ => "알 수 없음"
    };
}

internal static class RestartManager
{
    internal static FileUser[] FindUsers(string path)
    {
        var key = new StringBuilder(33);
        Check(RmStartSession(out uint session, 0, key));

        try
        {
            Check(RmRegisterResources(session, 1, [path], 0, IntPtr.Zero, 0, IntPtr.Zero));
            ProcessInfo[]? buffer = null;
            const int moreData = 234;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                uint count = (uint)(buffer?.Length ?? 0);
                int result = RmGetList(session, out uint needed, ref count, buffer, out _);
                if (result == moreData)
                {
                    buffer = new ProcessInfo[checked((int)needed)];
                    continue;
                }

                Check(result);
                return buffer is null ? [] : buffer.Take((int)count)
                    .Select(info => new FileUser(info.Process.Pid, info.Process.StartTime,
                        string.IsNullOrWhiteSpace(info.Name) ? $"PID {info.Process.Pid}" : info.Name,
                        info.Type, info.SessionId))
                    .OrderBy(user => user.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(user => user.Pid)
                    .ToArray();
            }

            throw new Win32Exception(moreData, "파일을 사용하는 프로세스 목록이 계속 바뀝니다. 다시 확인해 주세요.");
        }
        finally
        {
            RmEndSession(session);
        }
    }

    private static void Check(int result)
    {
        if (result != 0)
            throw new Win32Exception(result);
    }

    // FILETIME uses two DWORDs and must retain their native 4-byte alignment.
    [StructLayout(LayoutKind.Sequential)]
    private struct UniqueProcess
    {
        public int Pid;
        public uint StartLow;
        public uint StartHigh;

        public readonly long StartTime => (long)((ulong)StartHigh << 32 | StartLow);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessInfo
    {
        public UniqueProcess Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string ServiceName;
        public AppType Type;
        public uint Status;
        public uint SessionId;
        [MarshalAs(UnmanagedType.Bool)]
        public bool Restartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RmStartSession(out uint session, int flags, StringBuilder key);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RmRegisterResources(uint session, uint files,
        [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] paths,
        uint applications, IntPtr processes, uint services, IntPtr serviceNames);

    [DllImport("rstrtmgr.dll", ExactSpelling = true)]
    private static extern int RmGetList(uint session, out uint needed, ref uint count,
        [In, Out] ProcessInfo[]? processInfo,
        out uint rebootReasons);

    [DllImport("rstrtmgr.dll", ExactSpelling = true)]
    private static extern int RmEndSession(uint session);
}
