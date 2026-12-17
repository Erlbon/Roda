<#
.SYNOPSIS
    The Roda shell test, run inside the Windows 11 VM while Roda is the logon shell (docs/vm-shell-test.md).

.DESCRIPTION
    Windows PowerShell 5.1 (powershell.exe), as the signed-in test user, in a normal (not elevated) window.
    1. Facts, gathered without asking: the shell value, which of Windows' shell hosts run, start-up programs and
       whether they started, Store apps' start-up tasks, Active Setup (what would run), virtual desktops, Roda's state.
    2. Checks, one at a time: the script says what it will do, presses the keys or opens the page, takes a
       screenshot, lists the windows that appeared, and asks for a verdict:
         W works   P partly   M missing (nothing, or broken)   N cannot be tested here   S skip
    Results go to C:\RodaTest\results\<date time>\ : results.json, results.md, facts.json and the screenshots.
    The watchdog and sign-out checks come last, because they end the test session.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File C:\RodaTest\Test-RodaShell.ps1
    powershell -ExecutionPolicy Bypass -File C:\RodaTest\Test-RodaShell.ps1 -Only B01,B02
#>
[CmdletBinding()]
param(
    # Run only these checks (ids such as B01); the facts are always gathered.
    [string[]]$Only,
    # Gather the facts and stop.
    [switch]$FactsOnly,
    # Leave out the checks in round Z (watchdog, Shift at sign-in, sign out, restart, shut down).
    [switch]$NoEndChecks,
    [string]$ResultsRoot = 'C:\RodaTest\results',
    # Seconds to wait after a key or launch before the screenshot.
    [double]$Wait = 2.5
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') { throw 'Run this in Windows PowerShell 5.1 (powershell.exe): the toast test needs its WinRT support.' }

$stamp = Get-Date -Format 'yyyy-MM-dd HHmm'
$OutDir = Join-Path $ResultsRoot $stamp
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# ---------------------------------------------------------------------------------------------------------------
# Native helpers: window list, keys, screenshot
# ---------------------------------------------------------------------------------------------------------------
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static class RodaTestNative
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    public class Win
    {
        public long Handle; public int Pid; public string Process; public string Class; public string Title;
        public int X, Y, W, H;
        public override string ToString() { return string.Format("{0} [{1}] \"{2}\" {3}x{4} at {5},{6}", Process, Class, Title, W, H, X, Y); }
    }

    static string ProcName(uint pid)
    {
        try { return Process.GetProcessById((int)pid).ProcessName; } catch { return "pid " + pid; }
    }

    static Win Describe(IntPtr h)
    {
        var t = new StringBuilder(256); GetWindowText(h, t, 256);
        var c = new StringBuilder(256); GetClassName(h, c, 256);
        uint pid; GetWindowThreadProcessId(h, out pid);
        RECT r; GetWindowRect(h, out r);
        return new Win { Handle = h.ToInt64(), Pid = (int)pid, Process = ProcName(pid), Class = c.ToString(), Title = t.ToString(),
                         X = r.Left, Y = r.Top, W = r.Right - r.Left, H = r.Bottom - r.Top };
    }

    /// <summary>Visible, not cloaked, larger than 1x1 top-level windows.</summary>
    public static List<Win> Windows()
    {
        var list = new List<Win>();
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h)) return true;
            int cloaked; DwmGetWindowAttribute(h, 14, out cloaked, 4);   // DWMWA_CLOAKED
            if (cloaked != 0) return true;
            var w = Describe(h);
            if (w.W > 1 && w.H > 1) list.Add(w);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static Win Foreground() { var h = GetForegroundWindow(); return h == IntPtr.Zero ? null : Describe(h); }

    const uint KEYUP = 2, EXTENDED = 1;
    static bool IsExtended(byte vk) { return vk == 0x5B || vk == 0x5C || (vk >= 0x21 && vk <= 0x2E) || (vk >= 0xA6 && vk <= 0xB7); }
    static void Down(byte vk) { keybd_event(vk, 0, IsExtended(vk) ? EXTENDED : 0, UIntPtr.Zero); }
    static void Up(byte vk) { keybd_event(vk, 0, (IsExtended(vk) ? EXTENDED : 0) | KEYUP, UIntPtr.Zero); }

    /// <summary>Presses the modifiers, taps the key, and releases the modifiers after holdMs (0 = at once).</summary>
    public static void Chord(byte[] modifiers, byte key, int holdMs)
    {
        foreach (var m in modifiers) { Down(m); Thread.Sleep(30); }
        Down(key); Thread.Sleep(60); Up(key);
        if (holdMs > 0) Thread.Sleep(holdMs);
        for (int i = modifiers.Length - 1; i >= 0; i--) { Up(modifiers[i]); Thread.Sleep(30); }
    }
}
'@
[void][RodaTestNative]::SetProcessDPIAware()

$VK = @{
    Win = 0x5B; Ctrl = 0x11; Alt = 0x12; Shift = 0x10; Tab = 0x09; Esc = 0x1B; Enter = 0x0D
    Left = 0x25; Up = 0x26; Right = 0x27; Down = 0x28; Period = 0xBE; F4 = 0x73
    VolumeUp = 0xAF; VolumeDown = 0xAE; VolumeMute = 0xAD
}

function Send-Chord([string]$chord, [int]$holdMs = 0) {
    # "Win+Ctrl+D" -> modifiers Win, Ctrl and key D
    $parts = @($chord -split '\+')
    $mods = @()
    for ($i = 0; $i -lt $parts.Count - 1; $i++) { $mods += [byte]$VK[$parts[$i]] }
    $last = $parts[$parts.Count - 1]
    $key = if ($VK.ContainsKey($last)) { [byte]$VK[$last] } else { [byte][char]$last.ToUpper() }
    [RodaTestNative]::Chord([byte[]]$mods, $key, $holdMs)
}

function Save-Screenshot([string]$name) {
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
        $file = Join-Path $OutDir "$name.png"
        $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
        return (Split-Path $file -Leaf)
    }
    finally { $g.Dispose(); $bmp.Dispose() }
}

function Compare-Windows($before, $after) {
    $old = @{}; foreach ($w in $before) { $old[$w.Handle] = $true }
    @($after | Where-Object { -not $old.ContainsKey($_.Handle) })
}

# ---------------------------------------------------------------------------------------------------------------
# 1. Facts
# ---------------------------------------------------------------------------------------------------------------
Write-Host "Roda shell test - results in $OutDir" -ForegroundColor Cyan
Write-Host 'Gathering facts...'

$facts = [ordered]@{}
$os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$facts.Windows = "$($os.ProductName) $($os.DisplayVersion) build $($os.CurrentBuild).$($os.UBR) ($($os.EditionID))"
$facts.User = "$env:USERDOMAIN\$env:USERNAME"
$facts.When = (Get-Date).ToString('s')

$winlogonUser = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name Shell -ErrorAction SilentlyContinue).Shell
$winlogonAll = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name Shell -ErrorAction SilentlyContinue).Shell
$facts.ShellValue = [ordered]@{ ThisUser = $winlogonUser; EveryUser = $winlogonAll }
$RodaExe = if ($winlogonUser -and $winlogonUser -match 'Roda\.exe') { ($winlogonUser -replace '"', '').Trim() } else { 'C:\RodaTest\Roda\Roda.exe' }

# Windows' shell hosts: which run now, with Roda as the shell
$hosts = 'explorer', 'Roda', 'sihost', 'ShellExperienceHost', 'StartMenuExperienceHost', 'SearchHost', 'TextInputHost',
         'ctfmon', 'RuntimeBroker', 'SystemSettings', 'Widgets', 'PhoneExperienceHost', 'SecurityHealthSystray', 'TabTip'
$running = @{}   # process names, case-insensitive
Get-Process | ForEach-Object { $running[$_.ProcessName] = $true }
$facts.ShellHosts = [ordered]@{}
foreach ($h in $hosts) { $facts.ShellHosts[$h] = $running.ContainsKey($h) }
$facts.ExplorerRunning = $facts.ShellHosts['explorer']
if ($facts.ExplorerRunning) { Write-Warning 'explorer.exe is running: either Roda is not the shell this session, or something started Explorer. Facts still count; say so in the notes.' }

# Roda itself, through its control channel (needs Settings > Developer channel ticked)
$facts.Roda = [ordered]@{ Exe = $RodaExe; Running = $facts.ShellHosts['Roda'] }
if (Test-Path $RodaExe) {
    $facts.Roda.Version = (Get-Item $RodaExe).VersionInfo.ProductVersion
    try {
        $status = & $RodaExe /ctl status | Out-String
        $facts.Roda.ControlChannel = if ($LASTEXITCODE -eq 2) { 'off (tick Developer channel in Roda settings for status and log)' } else { $status.Trim() }
        if ($LASTEXITCODE -ne 2) { $facts.Roda.LogErrors = (& $RodaExe /ctl log lines=200 errors=true | Out-String).Trim() }
    } catch { $facts.Roda.ControlChannel = "could not ask: $($_.Exception.Message)" }
}

# Start-up programs (Run keys and Startup folders), and whether each one is running now
function Get-StartupApproved([string]$path) {
    $map = @{}
    $k = Get-Item $path -ErrorAction SilentlyContinue
    if ($k) { foreach ($n in $k.GetValueNames()) { $v = $k.GetValue($n); if ($v -is [byte[]] -and $v.Length -gt 0) { $map[$n] = ($v[0] -band 1) -eq 0 } } }
    $map
}
$approvedRun = Get-StartupApproved 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
$approvedHklm = Get-StartupApproved 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
$approvedFolder = Get-StartupApproved 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder'
$shellCom = New-Object -ComObject WScript.Shell

function Get-ExeName([string]$command) {
    if (-not $command) { return $null }
    $c = [Environment]::ExpandEnvironmentVariables($command.Trim())
    if ($c.StartsWith('"')) { $end = $c.IndexOf('"', 1); $c = if ($end -gt 1) { $c.Substring(1, $end - 1) } else { $c.Trim('"') } } else { $c = ($c -split '\s+(?=[-/])')[0] }
    [IO.Path]::GetFileNameWithoutExtension($c)
}

$startup = @()
foreach ($src in @(
        @{ Where = 'HKCU Run'; Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; Approved = $approvedRun },
        @{ Where = 'HKLM Run'; Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'; Approved = $approvedHklm },
        @{ Where = 'HKLM Run (32-bit)'; Path = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run'; Approved = $approvedHklm })) {
    $k = Get-Item $src.Path -ErrorAction SilentlyContinue
    if (-not $k) { continue }
    foreach ($n in $k.GetValueNames()) {
        $cmd = [string]$k.GetValue($n)
        $exe = Get-ExeName $cmd
        $startup += [pscustomobject]@{ Where = $src.Where; Name = $n; Command = $cmd
            Enabled = if ($src.Approved.ContainsKey($n)) { $src.Approved[$n] } else { $true }
            Running = [bool]($exe -and $running.ContainsKey($exe)) }
    }
}
foreach ($dir in @([Environment]::GetFolderPath('Startup'), [Environment]::GetFolderPath('CommonStartup'))) {
    Get-ChildItem $dir -File -ErrorAction SilentlyContinue | Where-Object Name -ne 'desktop.ini' | ForEach-Object {
        $target = if ($_.Extension -eq '.lnk') { $shellCom.CreateShortcut($_.FullName).TargetPath } else { $_.FullName }
        $exe = Get-ExeName ('"' + $target + '"')
        $startup += [pscustomobject]@{ Where = 'Startup folder'; Name = $_.Name; Command = $target
            Enabled = if ($approvedFolder.ContainsKey($_.Name)) { $approvedFolder[$_.Name] } else { $true }
            Running = [bool]($exe -and $running.ContainsKey($exe)) }
    }
}
$facts.StartupPrograms = $startup

# Store apps' start-up tasks (1861B), and whether their program is running
$storeTasks = @()
foreach ($pkg in Get-AppxPackage -ErrorAction SilentlyContinue) {
    if (-not $pkg.InstallLocation) { continue }
    $manifest = Join-Path $pkg.InstallLocation 'AppxManifest.xml'
    if (-not (Test-Path -LiteralPath $manifest)) { continue }
    $text = Get-Content -LiteralPath $manifest -Raw
    if ($text -notmatch 'StartupTask') { continue }
    try { $doc = [xml]$text } catch { continue }
    foreach ($ext in $doc.SelectNodes("//*[local-name()='Extension'][@Category='windows.startupTask']")) {
        $task = $ext.SelectSingleNode("*[local-name()='StartupTask']")
        $exePath = $ext.GetAttribute('Executable')
        if (-not $exePath) { $exePath = $ext.ParentNode.ParentNode.GetAttribute('Executable') }   # falls back to the app's own
        $exe = [IO.Path]::GetFileNameWithoutExtension($exePath)
        $storeTasks += [pscustomobject]@{ Package = $pkg.Name; TaskId = $(if ($task) { $task.GetAttribute('TaskId') })
            Executable = $exePath; EnabledByDefault = $(if ($task) { $task.GetAttribute('Enabled') })
            Running = [bool]($exe -and $running.ContainsKey($exe)) }
    }
}
$facts.StoreStartupTasks = $storeTasks

# Active Setup: the components that would run for this user at sign-in (HKCU version missing or older) - 1861B
function ConvertTo-Ver([string]$v) {
    # "11,0,22621,1" or "1.0" -> a version; missing parts count as 0
    $n = @([regex]::Matches([string]$v, '\d+') | Select-Object -First 4 | ForEach-Object { [int64]$_.Value })
    while ($n.Count -lt 4) { $n += 0 }
    [version]::new([int][Math]::Min($n[0], 2147483647), [int][Math]::Min($n[1], 2147483647), [int][Math]::Min($n[2], 2147483647), [int][Math]::Min($n[3], 2147483647))
}
$activeSetup = @()
foreach ($root in 'HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Active Setup\Installed Components') {
    foreach ($k in Get-ChildItem $root -ErrorAction SilentlyContinue) {
        $p = Get-ItemProperty $k.PSPath
        if (-not $p.StubPath) { continue }
        if ($null -ne $p.IsInstalled -and [int]$p.IsInstalled -eq 0) { continue }
        $userKey = 'HKCU:\SOFTWARE\Microsoft\Active Setup\Installed Components\' + $k.PSChildName
        $uv = (Get-ItemProperty $userKey -Name Version -ErrorAction SilentlyContinue).Version
        $activeSetup += [pscustomobject]@{ Id = $k.PSChildName; Name = $p.'(default)'; Version = $p.Version; UserVersion = $uv
            WouldRun = (-not (Test-Path $userKey)) -or ((ConvertTo-Ver $uv) -lt (ConvertTo-Ver $p.Version)); StubPath = $p.StubPath }
    }
}
$facts.ActiveSetup = $activeSetup

# Virtual desktops Windows knows of (their ids live in Explorer's key)
$vd = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops' -Name VirtualDesktopIDs -ErrorAction SilentlyContinue).VirtualDesktopIDs
$facts.VirtualDesktopsInRegistry = if ($vd) { $vd.Length / 16 } else { 0 }

# Permission to read other programs' notifications (902, decides 487)
try {
    $null = [Windows.UI.Notifications.Management.UserNotificationListener, Windows.UI.Notifications, ContentType = WindowsRuntime]
    $facts.NotificationListenerAccess = [string][Windows.UI.Notifications.Management.UserNotificationListener]::Current.GetAccessStatus()
} catch { $facts.NotificationListenerAccess = "could not ask: $($_.Exception.Message)" }

$facts.Screens = @([System.Windows.Forms.Screen]::AllScreens | ForEach-Object { "$($_.DeviceName) $($_.Bounds.Width)x$($_.Bounds.Height) primary=$($_.Primary)" })
$facts.StartScreenshot = Save-Screenshot '00-start'
$facts | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $OutDir 'facts.json') -Encoding UTF8

Write-Host ''
Write-Host "Windows:            $($facts.Windows)"
Write-Host "Shell (this user):  $($facts.ShellValue.ThisUser)"
Write-Host "Explorer running:   $($facts.ExplorerRunning)"
Write-Host "Shell hosts:        $((($facts.ShellHosts.GetEnumerator() | Where-Object Value).Name) -join ', ')"
Write-Host "Start-up programs:  $(@($startup | Where-Object { $_.Enabled -and -not $_.Running }).Count) enabled but not running, of $($startup.Count)"
Write-Host "Store start-up:     $($storeTasks.Count) tasks"
Write-Host "Active Setup:       $(@($activeSetup | Where-Object WouldRun).Count) would run for this user"
Write-Host "Virtual desktops:   $($facts.VirtualDesktopsInRegistry) in the registry"
Write-Host "Notification read:  $($facts.NotificationListenerAccess)"
if ($FactsOnly) { Write-Host "Facts saved to $OutDir\facts.json"; return }

# ---------------------------------------------------------------------------------------------------------------
# 2. Checks
#   Kind: Keys (press Keys), Launch (Start-Process Launch), Script (run Do), Look (look only; the tester acts)
#   Gap: the row of docs/shell-gap-analysis.md this check settles
# ---------------------------------------------------------------------------------------------------------------
$checks = @(
    # A. The logon basics (1863B)
    @{ Id = 'A01'; Gap = 'Be the logon shell'; Kind = 'Look'; Title = 'Roda came up as the shell'
       Hint = 'Menu bar, RodaBar, desktop icons and wallpaper are all there; no Explorer taskbar. Note how long sign-in took.' }
    @{ Id = 'A02'; Gap = 'Wallpaper, per screen'; Kind = 'Look'; Title = 'Wallpaper on each screen'
       Hint = 'If the VM has one screen, add a second in VMConnect''s display settings (or answer N).' }
    @{ Id = 'A03'; Gap = 'Run the Run/RunOnce keys and Startup folders'; Kind = 'Look'; Title = 'Start-up programs started'
       Hint = 'See the start-up list in facts.json: every enabled entry should be running. Tray icons for them present?' }
    @{ Id = 'A04'; Gap = 'Host other programs'' tray icons'; Kind = 'Look'; Title = 'Tray icons, including Windows Security'
       Hint = 'Open the tray overflow. Is the Windows Security shield there? Any icon missing compared with Explorer?' }
    @{ Id = 'A05'; Gap = 'Settings app (ms-settings)'; Kind = 'Launch'; Launch = 'ms-settings:'; Title = 'Settings app opens'
       Hint = 'Card 2049A says it does not with Roda as the shell. Does a Settings window appear and work?' }
    @{ Id = 'A06'; Gap = 'Settings app (ms-settings)'; Kind = 'Launch'; Launch = 'ms-settings:personalization'; Title = 'Settings > Personalisation' }
    @{ Id = 'A07'; Gap = 'Settings app (ms-settings)'; Kind = 'Launch'; Launch = 'ms-settings:lockscreen'; Title = 'Settings > Lock screen' }
    @{ Id = 'A08'; Gap = 'Settings app (ms-settings)'; Kind = 'Launch'; Launch = 'control.exe'; Title = 'Classic Control Panel opens' }

    # B. Explorer-hosted jobs (the 17 rows marked with a warning sign in the gap analysis)
    @{ Id = 'B01'; Gap = 'Win+X power-user menu'; Kind = 'Keys'; Keys = 'Win+X'; Title = 'Win+X menu' }
    @{ Id = 'B02'; Gap = 'Alt+Tab'; Kind = 'Keys'; Keys = 'Alt+Tab'; Hold = 1500; Title = 'Alt+Tab switcher'
       Hint = 'The screenshot is taken while Alt is held. Windows 11 style (thumbnails over a blurred backdrop) or the old icon grid?' }
    @{ Id = 'B03'; Gap = 'Task View (Win+Tab)'; Kind = 'Keys'; Keys = 'Win+Tab'; Title = 'Task View' }
    @{ Id = 'B04'; Gap = 'Snap layouts, Win+arrows'; Kind = 'Keys'; Keys = 'Win+Left'; Title = 'Win+Left snaps this window'
       Hint = 'Did this PowerShell window move to the left half? Is Snap Assist offered for the other half?' }
    @{ Id = 'B05'; Gap = 'Snap layouts, Win+arrows'; Kind = 'Keys'; Keys = 'Win+Z'; Title = 'Snap layouts (Win+Z)' }
    @{ Id = 'B06'; Gap = 'Virtual desktops'; Kind = 'Keys'; Keys = 'Win+Ctrl+D'; Title = 'New virtual desktop (Win+Ctrl+D)'
       Hint = 'Did the screen switch to an empty desktop? Roda''s bars still there? The next check closes it again.' }
    @{ Id = 'B07'; Gap = 'Virtual desktops'; Kind = 'Keys'; Keys = 'Win+Ctrl+F4'; Title = 'Close that desktop (Win+Ctrl+F4)' }
    @{ Id = 'B08'; Gap = 'Clipboard history (Win+V)'; Kind = 'Keys'; Keys = 'Win+V'; Title = 'Clipboard history' }
    @{ Id = 'B09'; Gap = 'Emoji panel (Win+.)'; Kind = 'Keys'; Keys = 'Win+Period'; Title = 'Emoji panel'
       Hint = 'Click into this PowerShell window first if needed; the panel opens at the text cursor.' }
    @{ Id = 'B10'; Gap = 'Cast (Win+K), project (Win+P)'; Kind = 'Keys'; Keys = 'Win+K'; Title = 'Cast (Win+K)' }
    @{ Id = 'B11'; Gap = 'Cast (Win+K), project (Win+P)'; Kind = 'Keys'; Keys = 'Win+P'; Title = 'Project (Win+P)' }
    @{ Id = 'B12'; Gap = 'Windows'' own Quick Settings panel'; Kind = 'Keys'; Keys = 'Win+A'; Title = 'Quick Settings (Win+A)' }
    @{ Id = 'B13'; Gap = 'Other programs'' notification history'; Kind = 'Keys'; Keys = 'Win+N'; Title = 'Notification centre and calendar (Win+N)' }
    @{ Id = 'B14'; Gap = 'Volume and brightness pop-up on the keys'; Kind = 'Keys'; Keys = 'VolumeUp'; Title = 'Volume pop-up on the volume key'
       Hint = 'Does Windows'' volume pop-up show? Does Roda''s volume item follow the change?' }
    @{ Id = 'B15'; Gap = 'Other programs'' toasts on screen'; Kind = 'Script'; Title = 'A program''s toast shows'
       Do = 'Toast'; Hint = 'A toast from Windows PowerShell was sent. Did it appear (bottom right)? Then press Win+N: is it in the history?' }
    @{ Id = 'B16'; Gap = 'Touch keyboard'; Kind = 'Launch'; Launch = "$env:CommonProgramFiles\microsoft shared\ink\TabTip.exe"; Title = 'Touch keyboard (TabTip)' }
    @{ Id = 'B17'; Gap = 'Safely remove hardware'; Kind = 'Look'; Title = 'Safely remove hardware'
       Hint = 'Attach a USB stick to the VM (or a VHD in Disk Management). Does the eject icon appear in the tray, and does ejecting work?' }
    @{ Id = 'B18'; Gap = 'AutoPlay on a new drive'; Kind = 'Look'; Title = 'AutoPlay'
       Hint = 'On the host: Set-VMDvdDrive -VMName <vm> -Path <some .iso>. Does an AutoPlay prompt or toast appear?' }
    @{ Id = 'B19'; Gap = 'Touch and touchpad gestures'; Kind = 'Look'; Title = 'Touch and touchpad gestures'
       Hint = 'A Hyper-V VM has no touchpad; answer N unless the VM has a touch screen passed through.' }

    # C. Windows' own panels by their routes (890)
    @{ Id = 'C01'; Gap = 'Windows'' own Quick Settings panel'; Kind = 'Launch'; Launch = 'ms-availablenetworks:'; Title = 'Windows'' network list (ms-availablenetworks:)' }
    @{ Id = 'C02'; Gap = 'Windows'' own Quick Settings panel'; Kind = 'Launch'; Launch = 'ms-actioncenter:'; Title = 'Windows'' notification centre (ms-actioncenter:)' }
    @{ Id = 'C03'; Gap = 'Task View (Win+Tab)'; Kind = 'Look'; Title = 'Roda''s own Task View command'
       Hint = 'Use Roda''s menu entry or button for Task View (TaskViewCommand). Does it open?' }

    # D. The rest of the VM list (902) and PowerToys (915)
    @{ Id = 'D01'; Gap = 'Host other programs'' tray icons'; Kind = 'Look'; Title = 'Dead tray icons go away'
       Hint = 'Start a program with a tray icon, end it in Task Manager. Does its icon stay until hovered, or vanish? (874)' }
    @{ Id = 'D02'; Gap = 'Which Win shortcuts Windows still handles'; Kind = 'Look'; Title = 'Other Win shortcuts'
       Hint = 'Try Win+I, Win+E, Win+R, Win+S, Win+D, Win+L (locks), Win+Shift+S, Win+Ctrl+Left/Right. Note each that does nothing.' }
    @{ Id = 'D03'; Gap = 'Screen added, removed, DPI changed'; Kind = 'Look'; Title = 'Screen added and removed (908)'
       Hint = 'Change the VM''s resolution and the scale in Display settings (or the classic dialog). Do the bars follow?' }
    @{ Id = 'D04'; Gap = '(915) PowerToys'; Kind = 'Look'; Title = 'PowerToys with Roda as the shell'
       Hint = 'Install it (winget install Microsoft.PowerToys), start it. Tray icon? FancyZones, Awake, Keyboard Manager, PowerToys Run work?' }
    @{ Id = 'D05'; Gap = 'Re-initialise after Explorer restarts (877)'; Kind = 'Look'; Title = 'Explorer ended and started again under Roda'
       Hint = 'Needs Roda started by hand beside Explorer, not as the logon shell. End explorer.exe in Task Manager, then Run new task: explorer.exe. Do the bars come back, do the window buttons and the tray icons match what is open, is Windows'' own taskbar hidden again? Note what is missing.' }
    @{ Id = 'D06'; Gap = 'Recycle Bin on the desktop (900)'; Kind = 'Look'; Title = 'Recycle Bin icon on the desktop'
       Hint = 'Is the bin on the desktop? Delete a file: within 3 seconds does the picture turn to full? Right-click: Open and Empty Recycle Bin there? After emptying, does it turn empty? Double-click opens it. Type "empty recycle bin" in the box: a row only when the bin holds something; Enter empties.' }

    # E. Built on 16 Dec 2026, none of it tried live yet. Roda is the logon shell in the VM unless a hint says otherwise.
    @{ Id = 'E01'; Gap = 'Middle-click new copy (868)'; Kind = 'Look'; Title = 'Middle-click a window bar button'
       Hint = 'Open Notepad. Middle-click its button on the window bar: a second Notepad opens (the default; Settings > Window bar > Middle-click action may say close instead). Shift + middle-click does the other one. On a File Explorer or Settings window (a Store app) no new copy.' }
    @{ Id = 'E02'; Gap = 'End task, Move, Size on a button (871)'; Kind = 'Look'; Title = 'Right-click menu of a window bar button'
       Hint = 'Right-click Notepad''s button: lines Move, Size and End task. Move and Size work like the window''s own system menu (Size greyed for a maximised window). End task ends Notepad at once, with no question. On Roda''s own button, if it has one, and on File Explorer: no End task.' }
    @{ Id = 'E03'; Gap = 'Drag a file over a button (869)'; Kind = 'Look'; Title = 'Drag a file over a bar button and over Show desktop'
       Hint = 'Open two Notepad windows and a folder with a file. Drag the file over the button of the window behind and hold half a second: that window comes forward. Hold it over Show desktop: the desktop shows (and stays shown). Nothing is dropped on the bar.' }
    @{ Id = 'E04'; Gap = 'Progress strip and overlay badge (870)'; Kind = 'Script'; Do = 'Progress'; Title = 'Progress strip and badge on this window''s bar button'
       Hint = 'Watch this window''s button on the bar while it runs (about 15 s): a green strip at 60 %, a yellow one (paused), a red one (error), a pale full one (indeterminate), then green at 80 % with a red dot on the icon; the tooltip then says "Roda test badge: 3 unread". Strip and dot in the picture, W. Evidence shows the answers Windows gave.' }
    @{ Id = 'E05'; Gap = 'Find Settings pages by name (881)'; Kind = 'Look'; Title = 'Settings pages in the search'
       Hint = 'As the shell: type "bluetooth" in the box and in Alt+Space: NO Settings group (Windows Settings may not open here; it is left out on purpose). Beside Explorer (start Roda.exe by hand after Z02, or on another PC): the group shows under the programs with Bluetooth & devices; Enter opens that page. Answer for what you could try; N for the rest.' }
    @{ Id = 'E06'; Gap = 'Programs ranked by use (878, 879)'; Kind = 'Script'; Do = 'UsedFile'; Title = 'Launch counts and word-start search'
       Hint = 'First, in the box or Alt+Space: type "note pad" (every word must start a word of the name: Notepad is found; "ote" finds nothing). Start Notepad from the row twice (close it between). Then answer here: the evidence lists the count file.' }
    @{ Id = 'E07'; Gap = 'Commands by typing (913)'; Kind = 'Look'; Title = 'Typed system commands'
       Hint = 'In the box: "my ip" lists the addresses (Enter copies one); "week" and "date" answer; "lock" locks (sign in again); "restart" and "shut down" ask first (answer No). "sleep" or "hibernate" only if the VM allows it.' }
    @{ Id = 'E08'; Gap = 'Win+1..9 (903)'; Kind = 'Look'; Title = 'Win+number on the bar buttons'
       Hint = 'With Notepad open as button 1: Win+1 minimises it if it is in front, brings it forward if not; Shift+Win+1 starts a new Notepad. Win+9 with fewer buttons does nothing.' }
    @{ Id = 'E09'; Gap = 'Keyboard layout item (897)'; Kind = 'Look'; Title = 'Keyboard layout follows the window with the focus'
       Hint = 'Add a second layout (Settings > Time and language > Language and region). Switch to it in Notepad and back to the first in another window: the layout item in Roda''s bar shows the layout of the window you are typing in. N if only one layout can be added.' }

    # Z. These end the session: last
    @{ Id = 'Z01'; Gap = 'Restart after a crash, fall back to Explorer'; Kind = 'Script'; Do = 'Watchdog1'; Title = 'Watchdog: Roda killed once comes back'; End = $true }
    @{ Id = 'Z02'; Gap = 'Restart after a crash, fall back to Explorer'; Kind = 'Script'; Do = 'Watchdog2'; Title = 'Watchdog: killed twice in a minute starts Explorer'; End = $true
       Hint = 'Wait a full minute after Z01 first, or the first kill here already counts as the second crash. After this, Explorer is running: sign out before testing anything else.' }
    @{ Id = 'Z04'; Gap = 'Switch user (885)'; Kind = 'Look'; Title = 'Switch user from the Roda menu'; End = $true
       Hint = 'Roda menu > This PC > Switch user: no question, the sign-in screen shows with the user list and this session stays (programs still open after signing back in). Also typed "switch user" in the box. Answer after doing it, in a run with -Only Z04.' }
    @{ Id = 'Z03'; Gap = 'Lock, sign out, sleep, hibernate, restart, shut down'; Kind = 'Look'; Title = 'Sign out, restart, shut down from Roda'; End = $true
       Hint = 'Answer after doing them, in a second run with -Only Z03. Also: hold Shift while signing in starts Explorer (482).' }
)

# The shell copy of Roda in this session: not the watchdog ("/watchdog=<pid>", Watchdog.cs) and not a /ctl client
function Get-ShellRoda {
    $sid = (Get-Process -Id $PID).SessionId
    @(Get-CimInstance Win32_Process -Filter "Name='Roda.exe'" |
        Where-Object { $_.SessionId -eq $sid -and $_.CommandLine -notmatch '/watchdog=|/ctl' } |
        ForEach-Object { [int]$_.ProcessId })
}
function Test-Watchdog { [bool](Get-CimInstance Win32_Process -Filter "Name='Roda.exe'" | Where-Object { $_.CommandLine -match '/watchdog=' }) }

function Invoke-ScriptCheck([string]$what) {
    switch ($what) {
        'Toast' {
            $null = [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]
            $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
            $texts = $xml.GetElementsByTagName('text')
            $null = $texts.Item(0).AppendChild($xml.CreateTextNode('Roda shell test'))
            $null = $texts.Item(1).AppendChild($xml.CreateTextNode("A toast sent at $(Get-Date -Format HH:mm:ss)"))
            $appId = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
            [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($appId).Show([Windows.UI.Notifications.ToastNotification]::new($xml))
            'toast sent'
        }
        'Progress' {
            # E04 (870): this window's own taskbar button gets progress and a badge through ITaskbarList3, as a copy or an installer would
            if (-not ('RodaTaskbarProgress' -as [type])) {
                Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

[ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ITaskbarList3Test
{
    [PreserveSig] int HrInit();
    [PreserveSig] int AddTab(IntPtr hwnd);
    [PreserveSig] int DeleteTab(IntPtr hwnd);
    [PreserveSig] int ActivateTab(IntPtr hwnd);
    [PreserveSig] int SetActiveAlt(IntPtr hwnd);
    [PreserveSig] int MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool full);
    [PreserveSig] int SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
    [PreserveSig] int SetProgressState(IntPtr hwnd, int flags);
    [PreserveSig] int RegisterTab(IntPtr tab, IntPtr mdi);
    [PreserveSig] int UnregisterTab(IntPtr tab);
    [PreserveSig] int SetTabOrder(IntPtr tab, IntPtr before);
    [PreserveSig] int SetTabActive(IntPtr tab, IntPtr mdi, uint reserved);
    [PreserveSig] int ThumbBarAddButtons(IntPtr hwnd, uint count, IntPtr buttons);
    [PreserveSig] int ThumbBarUpdateButtons(IntPtr hwnd, uint count, IntPtr buttons);
    [PreserveSig] int ThumbBarSetImageList(IntPtr hwnd, IntPtr list);
    [PreserveSig] int SetOverlayIcon(IntPtr hwnd, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string description);
}

public static class RodaTaskbarProgress
{
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    static ITaskbarList3Test Create()
    {
        var list = (ITaskbarList3Test)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090")));
        list.HrInit();
        return list;
    }
    // flags: 0 none, 1 indeterminate, 2 normal, 4 error, 8 paused; the answers are HRESULTs (00000000 is fine)
    public static string Set(int flags, ulong percent)
    {
        IntPtr hwnd = GetConsoleWindow();
        var list = Create();
        int state = list.SetProgressState(hwnd, flags);
        int value = (flags == 2 || flags == 4 || flags == 8) ? list.SetProgressValue(hwnd, percent, 100) : 0;
        return flags + "/" + percent + ": " + state.ToString("X8") + "," + value.ToString("X8");
    }
    public static string Badge()
    {
        IntPtr hwnd = GetConsoleWindow();
        using (var bmp = new Bitmap(16, 16))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.FillEllipse(Brushes.Red, 1, 1, 14, 14);
            return "badge: " + Create().SetOverlayIcon(hwnd, bmp.GetHicon(), "Roda test badge: 3 unread").ToString("X8");
        }
    }
}
'@
            }
            $notes = @()
            foreach ($step in @(@(2, 60, 'normal'), @(8, 60, 'paused'), @(4, 60, 'error'), @(1, 0, 'indeterminate'))) {
                $notes += $step[2] + ' ' + [RodaTaskbarProgress]::Set($step[0], $step[1])
                Start-Sleep -Seconds 3
                $null = Save-Screenshot ("E04-" + $step[2])
            }
            $notes += [RodaTaskbarProgress]::Set(2, 80)
            $notes += [RodaTaskbarProgress]::Badge()
            "screenshots E04-normal, -paused, -error, -indeterminate; " + ($notes -join '; ')
        }
        'UsedFile' {
            # E06 (878): Roda's own start count, kept in programs-used.txt in its data folder (the most started first)
            $f = @(Get-ChildItem $env:LOCALAPPDATA\Roda, C:\RodaTest -Recurse -Filter programs-used.txt -ErrorAction SilentlyContinue)
            if (-not $f) { return 'no programs-used.txt found: no program was started from the search or the Programs menu yet' }
            "$($f[0].FullName): " + ((Get-Content $f[0].FullName | Select-Object -First 5) -join ' | ')
        }
        'Watchdog1' {
            $old = Get-ShellRoda
            if (-not $old) { return 'Roda is not running' }
            $wd = Test-Watchdog
            Stop-Process -Id $old -Force; Start-Sleep 10
            $new = @(Get-ShellRoda | Where-Object { $old -notcontains $_ })
            "watchdog before: $wd; killed $($old -join ','); after 10 s: " + $(if ($new) { "Roda running again as $($new -join ',')" } else { 'no Roda' }) +
                "; explorer running: $([bool](Get-Process explorer -ErrorAction SilentlyContinue))"
        }
        'Watchdog2' {
            $notes = @()
            foreach ($i in 1, 2) {
                $p = Get-ShellRoda
                if ($p) { Stop-Process -Id $p -Force; $notes += "kill $i : $($p -join ',')" } else { $notes += "kill $i : no Roda" }
                Start-Sleep 8
            }
            $notes += "explorer running: $([bool](Get-Process explorer -ErrorAction SilentlyContinue)); Roda running: $([bool](Get-ShellRoda))"
            $notes -join '; '
        }
    }
}

$results = @()
# powershell -File hands "-Only E01,E02" over as one string
$Only = @($Only -split ',' | Where-Object { $_ })
$selected = $checks | Where-Object { (-not $Only -or $Only -contains $_.Id) -and -not ($NoEndChecks -and $_.End) }
Write-Host ''
Write-Host 'After each step, click back into this window to answer.' -ForegroundColor Gray

foreach ($c in $selected) {
    Write-Host ''
    Write-Host "[$($c.Id)] $($c.Title)" -ForegroundColor Yellow
    Write-Host "    Gap row: $($c.Gap)"
    $action = switch ($c.Kind) { 'Keys' { "press $($c.Keys)" } 'Launch' { "open $($c.Launch)" } 'Script' { 'run the step' } default { 'nothing (look and answer)' } }
    Write-Host "    The script will: $action"
    if ($c.Hint) { Write-Host "    $($c.Hint)" -ForegroundColor Gray }
    if ($c.End) { Write-Host '    This one ends or changes the session.' -ForegroundColor Red }
    $go = Read-Host '    Enter = go, S = skip, Q = stop here'
    if ($go -match '^[Qq]') { break }
    if ($go -match '^[Ss]') { $results += [pscustomobject]@{ Id = $c.Id; Title = $c.Title; Gap = $c.Gap; Verdict = 'Skipped'; Note = ''; Evidence = ''; Screenshot = '' }; continue }

    $before = [RodaTestNative]::Windows()
    $evidence = ''
    try {
        switch ($c.Kind) {
            'Keys' { $hold = 0; if ($c.Hold) { $hold = $c.Hold }; Send-Chord $c.Keys $hold }
            'Launch' { Start-Process $c.Launch }
            'Script' { $evidence = Invoke-ScriptCheck $c.Do }
        }
    } catch { $evidence = "error: $($_.Exception.Message)" }

    $shot = ''
    if ($c.Kind -ne 'Look') {
        Start-Sleep -Milliseconds ([int]($Wait * 1000))
        $shot = Save-Screenshot "$($c.Id)"
        $after = [RodaTestNative]::Windows()
        $newWins = Compare-Windows $before $after
        $fg = [RodaTestNative]::Foreground()
        $lines = @()
        if ($newWins) { $lines += 'new windows: ' + (($newWins | ForEach-Object { $_.ToString() }) -join ' | ') } else { $lines += 'no new window' }
        if ($fg) { $lines += "in front: $fg" }
        $evidence = (@($evidence) + $lines | Where-Object { $_ }) -join '; '
        Write-Host "    $evidence" -ForegroundColor DarkCyan
        Write-Host "    Screenshot: $shot"
    }

    do { $v = (Read-Host '    Verdict: W works, P partly, M missing, N cannot test here').ToUpper() } until ($v -in 'W', 'P', 'M', 'N')
    $note = Read-Host '    Note (what you saw; Enter for none)'
    $verdict = @{ W = 'Works'; P = 'Partly'; M = 'Missing'; N = 'Not testable' }[$v]
    $results += [pscustomobject]@{ Id = $c.Id; Title = $c.Title; Gap = $c.Gap; Verdict = $verdict; Note = $note; Evidence = $evidence; Screenshot = $shot }

    $results | ConvertTo-Json -Depth 3 | Set-Content (Join-Path $OutDir 'results.json') -Encoding UTF8
}

# ---------------------------------------------------------------------------------------------------------------
# 3. Report
# ---------------------------------------------------------------------------------------------------------------
$md = @("# Roda shell test, $stamp", '', "$($facts.Windows); user $($facts.User); Roda $($facts.Roda.Version).", '',
        "Shell value: $($facts.ShellValue.ThisUser). Explorer running at the start: $($facts.ExplorerRunning).", '',
        '| Check | Gap row | Verdict | Note | Evidence |', '| --- | --- | --- | --- | --- |')
foreach ($r in $results) {
    $clean = { param($s) ([string]$s) -replace '\|', '/' -replace '\r?\n', ' ' }
    $md += "| $($r.Id) $(& $clean $r.Title) | $(& $clean $r.Gap) | $($r.Verdict) | $(& $clean $r.Note) | $(& $clean $r.Evidence) |"
}
$md += '', '## Facts', '', 'Start-up programs enabled but not running:', ''
$md += @($startup | Where-Object { $_.Enabled -and -not $_.Running } | ForEach-Object { "- $($_.Where): $($_.Name) ($($_.Command))" })
$md += '', 'Active Setup components that would run for this user (1861B; check against the "Not wanted" list):', ''
$md += @($activeSetup | Where-Object WouldRun | ForEach-Object { "- $($_.Name) [$($_.Id)] $($_.StubPath)" })
$md += '', 'Store apps'' start-up tasks:', ''
$md += @($storeTasks | ForEach-Object { "- $($_.Package) $($_.TaskId): $($_.Executable), running $($_.Running)" })
$md += '', "Shell hosts running: $((($facts.ShellHosts.GetEnumerator() | Where-Object Value).Name) -join ', ')"
$md += "Virtual desktops in the registry: $($facts.VirtualDesktopsInRegistry). Notification reading: $($facts.NotificationListenerAccess)."
$md -join "`r`n" | Set-Content (Join-Path $OutDir 'results.md') -Encoding UTF8

Write-Host ''
Write-Host "Done: $($results.Count) checks. Results in $OutDir (results.md, results.json, facts.json, screenshots)." -ForegroundColor Cyan
Write-Host 'Collect them on the host with: .\Host-RodaVm.ps1 -Action Collect -VMName <vm>'
