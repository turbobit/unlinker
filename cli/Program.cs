using System.Text;

namespace Unlinker;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length == 0 || args is ["--help" or "-h"])
        {
            WriteUsage(Console.Out);
            return 0;
        }

        int adminIndex = Array.IndexOf(args, "--admin", Math.Min(2, args.Length));
        bool admin = adminIndex >= 0;
        if (admin)
        {
            if (Array.IndexOf(args, "--admin", adminIndex + 1) >= 0)
                return InvalidUsage();
            args = [.. args[..adminIndex], .. args[(adminIndex + 1)..]];
        }

        try
        {
            switch (args)
            {
                case ["check", var file]:
                    string checkPath = FileOperations.NormalizePath(file);
                    if (RunAsAdministrator(admin, ["check", checkPath]) is int checkExit)
                        return checkExit;
                    var attributes = FileOperations.ValidateFile(checkPath);
                    Console.WriteLine(FileOperations.DescribeDeletion(checkPath, attributes));
                    var users = RestartManager.FindUsers(checkPath);
                    Console.WriteLine("PID\t종류\t프로그램");
                    foreach (FileUser user in users)
                        Console.WriteLine($"{user.Pid}\t{user.TypeName}\t{user.Name}");
                    return 0;

                case ["delete", var file]:
                    string deletePath = FileOperations.NormalizePath(file);
                    if (RunAsAdministrator(admin, ["delete", deletePath]) is int deleteExit)
                        return deleteExit;
                    RecycleBin.MoveFile(deletePath);
                    Console.WriteLine($"휴지통으로 이동했습니다. {deletePath}");
                    return 0;

                case ["unlock", var file, .. var options]:
                    return Unlock(file, options, admin);

                default:
                    return InvalidUsage();
            }
        }
        catch (Exception error) when (FileOperations.IsOperationError(error))
        {
            Console.Error.WriteLine(Elevation.DescribeError(error));
            return 1;
        }
    }

    private static int Unlock(string file, string[] options, bool admin)
    {
        var pids = new HashSet<int>();
        bool all = false;
        bool force = false;
        for (int index = 0; index < options.Length; index++)
        {
            switch (options[index])
            {
                case "--all" when !all:
                    all = true;
                    break;
                case "--force" when !force:
                    force = true;
                    break;
                case "--pid" when index + 1 < options.Length:
                    foreach (string value in options[++index].Split(','))
                    {
                        if (!int.TryParse(value, out int pid) || pid <= 0)
                            return InvalidUsage();
                        pids.Add(pid);
                    }
                    break;
                default:
                    return InvalidUsage();
            }
        }

        if (all && pids.Count > 0)
            return InvalidUsage();

        string path = FileOperations.NormalizePath(file);
        if (RunAsAdministrator(admin, ["unlock", path, .. options]) is int exitCode)
            return exitCode;
        FileOperations.ValidateFile(path);
        FileUser[] users = RestartManager.FindUsers(path);
        FileUser[] targets = pids.Count == 0 ? users : users.Where(user => pids.Contains(user.Pid)).ToArray();
        var missing = pids.Except(targets.Select(user => user.Pid)).Order().ToArray();
        if (missing.Length > 0)
        {
            Console.Error.WriteLine($"파일을 사용 중인 프로세스 목록에 없는 PID: {string.Join(", ", missing)}");
            return 1;
        }

        if (targets.Length == 0)
        {
            Console.WriteLine("이 파일을 사용 중인 프로세스가 없습니다.");
            return 0;
        }

        var results = FileOperations.CloseUsers(path, targets, force);
        foreach (CloseResult result in results)
        {
            TextWriter output = result.Released ? Console.Out : Console.Error;
            output.WriteLine($"PID {result.User.Pid} ({result.User.Name}): {result.Message}");
        }

        return results.All(result => result.Released) ? 0 : 1;
    }

    private static int? RunAsAdministrator(bool requested, string[] arguments)
    {
        if (!requested || Elevation.IsElevated)
            return null;

        using var process = Elevation.Start(arguments);
        Console.Error.WriteLine("관리자 권한으로 실행했습니다. 출력은 관리자 콘솔에 표시됩니다.");
        process.WaitForExit();
        return process.ExitCode;
    }

    private static int InvalidUsage()
    {
        WriteUsage(Console.Error);
        return 2;
    }

    private static void WriteUsage(TextWriter output)
    {
        output.WriteLine("Unlinker.Cli.exe check <file> [--admin]");
        output.WriteLine("Unlinker.Cli.exe unlock <file> [--pid <PID[,PID...]> ... | --all] [--force] [--admin]");
        output.WriteLine("Unlinker.Cli.exe delete <file> [--admin]");
    }
}
