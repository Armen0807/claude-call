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
    const int TimeoutMs = 15000, RetryMs = 50, PatienceMs = 1000;
    const int SW_RESTORE = 9;

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);

    static readonly Condition StartOrEnd = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
        new OrCondition(StartNames.Concat(new[] { EndName }).Select(name => (Condition)new PropertyCondition(AutomationElement.NameProperty, name)).ToArray()));

    static readonly TreeWalker PageOf = new TreeWalker(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));

    /// <summary>Makes the app list its buttons, which is slow the first time only.</summary>
    public static void WarmUp()
    {
        FindButton(FindWindow());
    }

    /// <summary>Ends the call in progress, leaving the windows as they are; else starts one.</summary>
    /// <param name="isAppShown">Whether starting a call brings the app to the front. An app without a window, or whose button stays missing, is shown either way.</param>
    /// <returns>Whether a call was started, rather than ended; null when no button showed up in time.</returns>
    public static bool? Toggle(bool isAppShown)
    {
        var watch = Stopwatch.StartNew();
        var isShown = false;
        while (watch.ElapsedMilliseconds < TimeoutMs)
        {
            var window = FindWindow();
            try
            {
                var button = FindFreshButton(window);
                var isInCall = button != null && IsEnd(button);
                var needsApp = isAppShown || window == IntPtr.Zero || (button == null && watch.ElapsedMilliseconds > PatienceMs);
                if (!isInCall && !isShown && needsApp) { ShowApp(window); isShown = true; }
                if (button != null)
                {
                    ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    return !isInCall;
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

    /// <summary>The button as it is now: while the window is minimized or covered, the app goes on listing the one from before.</summary>
    /// <remarks>The new one is known by agreeing with the microphone. They may never agree, as during dictation: the wait is short.</remarks>
    static AutomationElement FindFreshButton(IntPtr window)
    {
        const int settleMs = 600, refreshMs = 30;
        var button = FindButton(window);
        if (button == null) return null;
        var isListening = CallAudio.IsListening();
        var page = PageOf.GetParent(button);
        var watch = Stopwatch.StartNew();
        do
        {
            Refresh(page);
            Thread.Sleep(refreshMs);
            button = FindButton(window);
        }
        while ((button == null || IsEnd(button) != isListening) && watch.ElapsedMilliseconds < settleMs);
        return button;
    }

    /// <summary>Asks the page to scroll to itself: nothing moves, but the app lists its buttons anew.</summary>
    static void Refresh(AutomationElement page)
    {
        object scroll;
        if (page != null && page.TryGetCurrentPattern(ScrollItemPattern.Pattern, out scroll)) ((ScrollItemPattern)scroll).ScrollIntoView();
    }

    static bool IsEnd(AutomationElement button)
    {
        return button.Current.Name == EndName;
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
