using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Unlinker;

internal static class ExplorerMenu
{
    private const string MenuKey = @"Software\Classes\*\shell\Unlinker.CheckFile";

    internal static bool IsInstalled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey);
        return key is not null;
    }

    internal static void SetInstalled(bool enabled)
    {
        if (enabled)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(MenuKey);
            using RegistryKey command = key.CreateSubKey("command");
            string executable = Application.ExecutablePath;
            command.SetValue("", $"\"{executable}\" \"%1\"");
            key.SetValue("MUIVerb", "Unlinker로 파일 잠금 확인");
            key.SetValue("Icon", $"\"{executable}\",0");
            key.SetValue("MultiSelectModel", "Single");
        }
        else
        {
            Registry.CurrentUser.DeleteSubKeyTree(MenuKey, throwOnMissingSubKey: false);
        }

        const int associationChanged = 0x08000000;
        SHChangeNotify(associationChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
