// Waits for a key, then starts a call in the session shown in the Claude app, or ends the one there is.
// ClaudeCall.exe [key], such as PageUp or Ctrl+Alt+PageUp; the key is in the target of the "Claude call" shortcut.
// Build: install.ps1. What the last press did, and in how long, is in last-run.txt.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

static class ClaudeCall
{
    // buttons are found by their English name; change these if the app renames them
    const string InCall = "End call";
    static readonly string[] Start = { "Talk to Claude", "Use voice mode" };
    const string App = @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude";
    const int TimeoutMs = 15000, RetryMs = 50;
    const uint WM_HOTKEY = 0x312, MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    const int SW_RESTORE = 9;

    [StructLayout(LayoutKind.Sequential)]
    struct Msg { public IntPtr Window; public uint Id; public IntPtr W, L; public uint Time; public int X, Y; }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern int GetMessage(out Msg message, IntPtr window, uint min, uint max);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);

    static readonly Condition CallButton = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
        new OrCondition(Start.Concat(new[] { InCall }).Select(name => (Condition)new PropertyCondition(AutomationElement.NameProperty, name)).ToArray()));

    static IntPtr FindWindow()
    {
        foreach (var process in Process.GetProcessesByName("claude"))
            using (process)
            {
                try { if (process.MainWindowHandle != IntPtr.Zero && process.MainModule.FileName.Contains("WindowsApps")) return process.MainWindowHandle; }
                catch (Exception) { } // it ended meanwhile, or is not ours to read
            }
        return IntPtr.Zero;
    }

    static AutomationElement FindButton(IntPtr window)
    {
        try { return window == IntPtr.Zero ? null : AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, CallButton); }
        catch (ElementNotAvailableException) { return null; } // the page was being redrawn
    }

    static void Show(IntPtr window)
    {
        if (window == IntPtr.Zero) { Process.Start("explorer.exe", App); return; }
        if (IsIconic(window)) ShowWindow(window, SW_RESTORE);
        SetForegroundWindow(window);
    }

    // Ends the call there is, leaving the windows as they are; else shows the app and starts one.
    static string Toggle()
    {
        var watch = Stopwatch.StartNew();
        var isShown = false;
        while (watch.ElapsedMilliseconds < TimeoutMs)
        {
            var window = FindWindow();
            var button = FindButton(window);
            try
            {
                var isInCall = button != null && button.Current.Name == InCall;
                if (!isInCall && !isShown) { Show(window); isShown = true; }
                if (button != null)
                {
                    ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    return (isInCall ? "call ended, " : "call started, ") + watch.ElapsedMilliseconds + " ms";
                }
            }
            catch (ElementNotAvailableException) { } // redrawn meanwhile: look again
            Thread.Sleep(RetryMs);
        }
        return null;
    }

    static void Tell(string text)
    {
        MessageBox.Show(text, "Claude call", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
    }

    [MTAThread]
    static void Main(string[] arguments)
    {
        bool isFirst;
        using (new Mutex(true, "ClaudeCall", out isFirst))
        {
            if (!isFirst) return;
            var name = arguments.Length > 0 ? arguments[0] : "PageUp";
            Keys keys;
            try { keys = (Keys)new KeysConverter().ConvertFromInvariantString(name); }
            catch (Exception) { Tell("Unknown key: " + name); return; }
            var modifiers = MOD_NOREPEAT | ((keys & Keys.Alt) != 0 ? MOD_ALT : 0) | ((keys & Keys.Control) != 0 ? MOD_CONTROL : 0) | ((keys & Keys.Shift) != 0 ? MOD_SHIFT : 0);
            if (!RegisterHotKey(IntPtr.Zero, 1, modifiers, (uint)(keys & Keys.KeyCode))) { Tell("Another program already uses " + name + "."); return; }
            FindButton(FindWindow()); // the first search is the slow one: done now, not at the first press
            Msg message;
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0)
            {
                if (message.Id != WM_HOTKEY) continue;
                string result;
                try { result = Toggle(); }
                catch (Exception error) { result = "failed: " + error; }
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-run.txt"), result ?? "no call button found");
                if (result == null) Tell("No call button in the Claude window. Open a session first.");
            }
        }
    }
}
