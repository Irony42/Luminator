using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Luminator.App;

/// <summary>"Start with Windows", for the current user only.</summary>
internal static class StartupEntry
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Luminator";

    private static string Command => $"\"{Environment.ProcessPath}\" {App.HiddenOption}";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(Name, Command); else key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }

    /// <summary>Follows the program when its folder moved. A second copy never takes the place of the first.</summary>
    public static void Refresh()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            if (key?.GetValue(Name) is string command && !File.Exists(command.Split('"').ElementAtOrDefault(1))) Enabled = true;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or SecurityException or IOException) { }
    }
}
