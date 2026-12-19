# Claude Call

One key to start or end a voice call with Claude, from anywhere in Windows.

Press **Page Up**: the Claude desktop app comes to the front and a call starts in the session it shows. Press it again, from any app, and the call ends.

> Unofficial project, not affiliated with or endorsed by Anthropic.

## Requirements

- Windows 10 or 11, 64-bit
- The [Claude desktop app](https://claude.com/download), in English, with voice calls available in your sessions (the **Talk to Claude** button)

There is nothing else to install: the program is built with the C# compiler that comes with Windows.

## Install

```powershell
git clone https://github.com/Willdu69/claude-call.git
cd claude-call
powershell -ExecutionPolicy Bypass -File install.ps1
```

This builds `ClaudeCall.exe`, puts a **Claude call** shortcut on your desktop and starts the program. Keep the folder: the shortcut points to it.

## Use

| You want to | Do this |
|---|---|
| Start a call | Open a session in Claude, then press Page Up |
| End the call | Press Page Up again |
| Turn the program on | Double-click **Claude call** on the desktop |
| Turn it off | End `ClaudeCall` in Task Manager, or run `Stop-Process -Name ClaudeCall` |

While the program runs, the key is taken in every app, so Page Up no longer scrolls. Once it is off, the key works as usual again.

It does not start with Windows. To make it do so, press `Win+R`, open `shell:startup` and copy the desktop shortcut there.

### Change the key

Run the installer again with another key:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1 -Key Ctrl+Alt+PageUp
```

Names are those of the .NET [`Keys`](https://learn.microsoft.com/dotnet/api/system.windows.forms.keys) list, such as `F9`, `Pause` or `Ctrl+Shift+F12`.

## How it works

[`ClaudeCall.cs`](ClaudeCall.cs) is a single file with no window:

1. It registers the key with Windows (`RegisterHotKey`) and sleeps until it is pressed.
2. It looks for the call button in the Claude window through UI Automation, the interface screen readers use.
3. If it finds **End call**, it presses it and leaves your windows as they are. Otherwise it brings Claude to the front and presses **Talk to Claude**.

It runs on your machine only: it makes no network request and records no sound. The call itself is the Claude app's own.

**Why not a plain shortcut key?** Windows can give a desktop shortcut its own key, and the first version did that. On the machine it was written on, Windows took about 3 seconds to react. Listening for the key directly brought the whole thing down to about 0.1 second.

## Troubleshooting

`last-run.txt`, next to the program, says what the last key press did and how long it took.

- **"No call button in the Claude window"**: open a session first. If one is open, the app may have renamed its buttons, or be in another language: change the names at the top of `ClaudeCall.cs` and run `install.ps1` again.
- **"Another program already uses PageUp"**: pick another key, as above.
- **The app is never found**: only the packaged version of Claude, installed under `WindowsApps`, is recognised.
