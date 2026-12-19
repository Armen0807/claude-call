using System.Reflection;
using Microsoft.Win32;

/// <summary>What the user chose, kept in the registry under their own account.</summary>
static class Settings
{
    const string Home = @"HKEY_CURRENT_USER\Software\ClaudeCall", KeyValue = "Hotkey";
    const string StartupPath = @"Software\Microsoft\Windows\CurrentVersion\Run", StartupValue = "ClaudeCall";

    /// <summary>Whether a key was ever saved.</summary>
    public static bool HasHotkey { get { return Hotkey.FromText(ReadHotkeyText()) != null; } }

    public static Hotkey Hotkey
    {
        get { return Hotkey.FromText(ReadHotkeyText()) ?? Hotkey.Default; }
        set { Registry.SetValue(Home, KeyValue, value.ToText()); }
    }

    /// <summary>Whether Windows starts the program when the user signs in.</summary>
    public static bool LaunchesAtStartup
    {
        get { using (var startup = Registry.CurrentUser.OpenSubKey(StartupPath)) return startup != null && (startup.GetValue(StartupValue) as string) == StartupCommand; }
        set
        {
            using (var startup = Registry.CurrentUser.CreateSubKey(StartupPath))
            {
                if (value) startup.SetValue(StartupValue, StartupCommand);
                else startup.DeleteValue(StartupValue, false);
            }
        }
    }

    static string StartupCommand { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; } }

    static string ReadHotkeyText()
    {
        return Registry.GetValue(Home, KeyValue, null) as string;
    }
}
