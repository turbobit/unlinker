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

        try
        {
            switch (args)
            {
                case ["check", var file]:
                    string checkPath = FileOperations.NormalizePath(file);
                    var attributes = FileOperations.ValidateFile(checkPath);
                    Console.WriteLine(FileOperations.DescribeDeletion(checkPath, attributes));
                    var users = RestartManager.FindUsers(checkPath);
                    Console.WriteLine("PID\t종류\t프로그램");
                    foreach (FileUser user in users)
                        Console.WriteLine($"{user.Pid}\t{user.TypeName}\t{user.Name}");
                    return 0;

                case ["delete", var file]:
                    string deletePath = FileOperations.NormalizePath(file);
                    RecycleBin.MoveFile(deletePath);
                    Console.WriteLine($"휴지통으로 이동했습니다. {deletePath}");
                    return 0;

                case ["unlock", var file, "--pid", var pidText, .. var flags]
                    when int.TryParse(pidText, out int pid) && pid > 0 && flags is [] or ["--force"]:
                    string unlockPath = FileOperations.NormalizePath(file);
                    FileOperations.ValidateFile(unlockPath);
                    var target = RestartManager.FindUsers(unlockPath).FirstOrDefault(user => user.Pid == pid);
                    if (target is null)
                    {
                        Console.Error.WriteLine($"PID {pid}는 이 파일의 사용 프로세스 목록에 없습니다.");
                        return 1;
                    }

                    var result = FileOperations.CloseUser(unlockPath, target, flags.Length != 0);
                    Console.WriteLine(result.Message);
                    return result.Released ? 0 : 1;

                default:
                    WriteUsage(Console.Error);
                    return 2;
            }
        }
        catch (Exception error) when (FileOperations.IsOperationError(error))
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static void WriteUsage(TextWriter output)
    {
        output.WriteLine("Unlinker.Cli.exe check <file>");
        output.WriteLine("Unlinker.Cli.exe unlock <file> --pid <PID> [--force]");
        output.WriteLine("Unlinker.Cli.exe delete <file>");
    }
}
