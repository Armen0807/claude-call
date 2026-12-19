# Builds ClaudeCall.exe with the C# compiler Windows ships, puts "Claude call" on the desktop and starts it.
# Run it again to rebuild, or to change the key: install.ps1 -Key Ctrl+Alt+PageUp
param([string]$Key = 'PageUp')
$ErrorActionPreference = 'Stop'

$exe = "$PSScriptRoot\ClaudeCall.exe"
$running = Get-Process ClaudeCall -ErrorAction SilentlyContinue
if ($running) { $running | Stop-Process; $running | Wait-Process -Timeout 5 }

$net = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
& "$net\csc.exe" /nologo /target:winexe /optimize /out:"$exe" /lib:"$net\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:System.Windows.Forms.dll "$PSScriptRoot\ClaudeCall.cs"
if ($LASTEXITCODE) { throw 'ClaudeCall.cs did not compile' }

$path = "$([Environment]::GetFolderPath('Desktop'))\Claude call.lnk"
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
$shortcut.TargetPath = $exe
$shortcut.Arguments = $Key
$shortcut.WorkingDirectory = $PSScriptRoot
$shortcut.Save()

explorer.exe $path # started by the desktop, so it outlives this window
"Claude call is running: press $Key to start or end a call."
