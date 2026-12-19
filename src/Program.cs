using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

/// <summary>Ties the key, the overlay, the settings and the icon by the clock together, until the user quits.</summary>
sealed class Program : Application
{
    const string Name = "Claude Call", InstanceId = "ClaudeCall", ShowSettingsId = "ClaudeCall.ShowSettings";

    readonly HotkeyListener listener;
    readonly Forms.NotifyIcon trayIcon;
    readonly Overlay overlay = new Overlay();
    SettingsWindow settings;
    int isToggling;

    Program()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        listener = new HotkeyListener(ToggleCall);
        trayIcon = BuildTrayIcon(ShowSettings, Shutdown);
        Exit += (sender, e) => trayIcon.Dispose();
    }

    /// <summary>Runs the program, or opens the settings of the one already running.</summary>
    [STAThread]
    static void Main()
    {
        bool isFirst;
        using (new Mutex(true, InstanceId, out isFirst))
        using (var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsId))
        {
            if (!isFirst) { showSettings.Set(); return; }
            var program = new Program();
            ThreadPool.RegisterWaitForSingleObject(showSettings, (state, isTimeout) => program.Dispatcher.BeginInvoke((Action)program.ShowSettings), null, Timeout.Infinite, false);
            program.Dispatcher.BeginInvoke((Action)program.Begin);
            program.Run();
        }
    }

    static Forms.NotifyIcon BuildTrayIcon(Action showSettings, Action quit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Settings", null, (sender, e) => showSettings());
        menu.Items.Add("Quit", null, (sender, e) => quit());
        var icon = new Forms.NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = Name, ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (sender, e) => { if (e.Button == Forms.MouseButtons.Left) showSettings(); };
        return icon;
    }

    static string ToggleSafely()
    {
        try { return CallButton.Toggle(); }
        catch (Exception error) { return "failed: " + error; }
    }

    static void RecordLastRun(string outcome)
    {
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-run.txt"), outcome);
    }

    void Begin()
    {
        var hotkey = Settings.Hotkey;
        if (!listener.TryListen(hotkey)) Tell(hotkey.Label + " is already used by another program. Pick another key in the settings.");
        if (!Settings.HasHotkey) { Settings.Hotkey = hotkey; ShowSettings(); }
        CallAudio.Watch(levels => Dispatcher.BeginInvoke((Action)(() => overlay.Follow(levels))));
        Task.Run((Action)CallButton.WarmUp);
    }

    /// <remarks>Away from the window's thread, which draws the overlay meanwhile. A press during another is ignored.</remarks>
    void ToggleCall()
    {
        if (Interlocked.Exchange(ref isToggling, 1) == 1) return;
        Task.Run(() =>
        {
            var outcome = ToggleSafely();
            Interlocked.Exchange(ref isToggling, 0);
            RecordLastRun(outcome ?? "no call button found");
            if (outcome == null) Dispatcher.BeginInvoke((Action)(() => Tell("No call button in the Claude window. Open a session first.")));
        });
    }

    void ShowSettings()
    {
        if (settings == null)
        {
            settings = new SettingsWindow(listener);
            settings.Closed += (sender, e) => settings = null;
            settings.Show();
        }
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        settings.Activate();
    }

    void Tell(string message)
    {
        trayIcon.ShowBalloonTip(5000, Name, message, Forms.ToolTipIcon.Warning);
    }
}
