using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

/// <summary>The call button of the session shown in the Claude app, pressed through UI Automation.</summary>
/// <remarks>Buttons are found by their English names: change them here if the app renames them.</remarks>
static class CallButton
{
    const string EndName = "End call";
    static readonly string[] StartNames = { "Talk to Claude", "Use voice mode" };
    const string App = @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude";
    const int TimeoutMs = 15000, RetryMs = 50;
    const int SW_RESTORE = 9;

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);

    static readonly Condition StartOrEnd = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
        new OrCondition(StartNames.Concat(new[] { EndName }).Select(name => (Condition)new PropertyCondition(AutomationElement.NameProperty, name)).ToArray()));

    /// <summary>Makes the app list its buttons, which is slow the first time only.</summary>
    public static void WarmUp()
    {
        FindButton(FindWindow());
    }

    /// <summary>Ends the call in progress, leaving the windows as they are; else shows the app and starts one.</summary>
    /// <returns>What was done and in how long; null when no button showed up in time.</returns>
    public static string Toggle()
    {
        var watch = Stopwatch.StartNew();
        var isShown = false;
        while (watch.ElapsedMilliseconds < TimeoutMs)
        {
            var window = FindWindow();
            var button = FindButton(window);
            try
            {
                var isInCall = button != null && button.Current.Name == EndName;
                if (!isInCall && !isShown) { ShowApp(window); isShown = true; }
                if (button != null)
                {
                    ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    return (isInCall ? "call ended, " : "call started, ") + watch.ElapsedMilliseconds + " ms";
                }
            }
            catch (ElementNotAvailableException) { /* WARNING: the page redraws at any time; look again */ }
            Thread.Sleep(RetryMs);
        }
        return null;
    }

    static IntPtr FindWindow()
    {
        foreach (var process in Process.GetProcessesByName("claude"))
            using (process)
            {
                try { if (process.MainWindowHandle != IntPtr.Zero && process.MainModule.FileName.Contains("WindowsApps")) return process.MainWindowHandle; }
                catch (Exception) { /* WARNING: it may end meanwhile, or not be ours to read */ }
            }
        return IntPtr.Zero;
    }

    static AutomationElement FindButton(IntPtr window)
    {
        try { return window == IntPtr.Zero ? null : AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, StartOrEnd); }
        catch (ElementNotAvailableException) { return null; }
    }

    static void ShowApp(IntPtr window)
    {
        if (window == IntPtr.Zero) { Process.Start("explorer.exe", App); return; }
        if (IsIconic(window)) ShowWindow(window, SW_RESTORE);
        SetForegroundWindow(window);
    }
}
