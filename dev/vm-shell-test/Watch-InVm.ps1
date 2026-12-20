<#
.SYNOPSIS
    Runs inside the test VM while the test user is signed in: applies what Host-RodaVm.ps1 -Action Update drops.

.DESCRIPTION
    The host copies update.zip (the changed files) and then update.go to C:\RodaTest: the id of the Prepare it was made
    for, then the files to delete, one a line.
    This ends Roda and its watchdog, puts the files into C:\RodaTest\Roda and starts both again. No Windows restart,
    nothing typed. Prepare-InVm.ps1 puts its starter in the Startup folder. A log goes to C:\RodaTest\update.log.

    After an update, and after a Prepare, it tells the waiting host how it went with a square in the middle of the
    screen for three seconds: magenta when Roda is ready, yellow when the update or Roda's start failed.
#>
$ErrorActionPreference = 'Stop'
$root = 'C:\RodaTest'
$log = Join-Path $root 'update.log'
. (Join-Path $PSScriptRoot 'Common-InVm.ps1')
$target = Join-Path $root 'Roda'
$exe = Join-Path $target 'Roda.exe'
$zip = Join-Path $root 'update.zip'
$go = Join-Path $root 'update.go'
$taken = Join-Path $root 'update.taken'
$announce = Join-Path $root 'announce'   # there when the host is waiting for a start that follows a Windows restart

# Roda's log of the Roda that began at $since (it starts a new file at every start)
function Get-RodaLog([datetime]$since) {
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Roda\Logs') -Filter '*.log' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d\d-\d\d-\d{4}\.log$' -and $_.LastWriteTime -ge $since } |
        Get-Content
}

# What Windows and Roda say about a start that did not finish: the screen is black then, so update.log has to tell
function Write-WhyNotReady([datetime]$since) {
    try {
        $running = Get-RodaProcess $target | Where-Object { $_.CommandLine -notmatch '/watchdog=' }
        Write-Log "NOT READY: Roda $(if ($running) { 'is running but has not said it is ready' } else { 'is not running' })"
        $events = @(Get-WinEvent -ErrorAction SilentlyContinue -FilterHashtable @{
            LogName = 'Application'; ProviderName = '.NET Runtime', 'Application Error'; StartTime = $since
        } | Where-Object { $_.Message -match 'Roda\.exe' })
        # .NET's entry names the exception; Windows' own, written after it, only has a code
        $crash = @($events | Where-Object { $_.ProviderName -eq '.NET Runtime' }) + $events | Select-Object -First 1
        if ($crash) { Write-Log "Windows says: $(($crash.Message -split '\r?\n' | Select-Object -First 12) -join "`r`n    ")" }
        $errors = Get-RodaLog $since | Where-Object { $_ -match '\] (Error|Fatal): ' } | Select-Object -Last 5
        foreach ($line in $errors) { Write-Log "Roda's log: $line" }
        if (-not $crash -and -not $errors) { Write-Log 'Neither the Windows Application log nor Roda''s log says why' }
    }
    catch { Write-Log "Could not read why: $($_.Exception.Message)" }
}

# Roda's own log line for "start-up work done" (Info level, Roda's default)
function Wait-RodaReady([datetime]$since) {
    $end = (Get-Date).AddSeconds(150)   # a first start after an update has taken 90 s in the VM; the host waits longer
    while ((Get-Date) -lt $end) {
        if (Get-RodaLog $since | Select-String -SimpleMatch 'Roda ready in') { return $true }
        Start-Sleep -Milliseconds 500
    }
    Write-WhyNotReady $since
    $false
}

function Show-Result([bool]$ready) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    # A tool window that takes the focus: Roda's bar names the program in front, and only looks again when another window
    # comes to the front. This one has no name there, so nothing of this script's console is left in the bar.
    Add-Type -ReferencedAssemblies System.Windows.Forms -TypeDefinition @'
public class RodaTestMark : System.Windows.Forms.Form {
    protected override System.Windows.Forms.CreateParams CreateParams {
        get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; }   // WS_EX_TOOLWINDOW
    }
}
'@
    if ($ready) { Start-Sleep 3 }   # the bars' last labels are drawn just after the log line
    $mark = New-Object RodaTestMark
    $mark.FormBorderStyle = 'None'
    $mark.TopMost = $true
    $mark.ShowInTaskbar = $false
    $mark.Size = New-Object Drawing.Size(200, 200)
    # The host reads the middle of the whole screen; CenterScreen centres in the work area, which a pinned status panel narrows
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $mark.StartPosition = 'Manual'
    $mark.Location = New-Object Drawing.Point(($screen.Left + ($screen.Width - 200) / 2), ($screen.Top + ($screen.Height - 200) / 2))
    $mark.BackColor = if ($ready) { [Drawing.Color]::Magenta } else { [Drawing.Color]::Yellow }
    $mark.Show()
    $mark.Activate()
    $mark.Refresh()
    Start-Sleep 3
    $mark.Close()
}

$once = New-Object Threading.Mutex($false, 'Roda-test-watch')
if (-not $once.WaitOne(0)) { exit }

# A screen that has gone to sleep is black to the host, so it would miss the square: kept on while this runs
Add-Type -Namespace RodaTest -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);'
[void][RodaTest.Power]::SetThreadExecutionState([uint32]2147483650)   # ES_CONTINUOUS | ES_DISPLAY_REQUIRED

# Looked for at the start only: one written later is for the Watch-InVm.ps1 of the next sign-in
if (Test-Path $announce) {
    try {
        Remove-Item $announce -Force
        $shell = Get-RodaProcess $target | Where-Object { $_.CommandLine -notmatch '/watchdog=' } | Select-Object -First 1
        if (-not $shell) { Write-WhyNotReady (Get-CimInstance Win32_OperatingSystem).LastBootUpTime }
        Show-Result ($shell -and (Wait-RodaReady $shell.CreationDate))
    }
    catch { Write-Log "FAILED to report: $($_.Exception.Message)" }
}

while ($true) {
    Start-Sleep -Milliseconds 500
    if (-not (Test-Path $go)) { continue }
    # The move fails while the host is still writing the file
    try { Move-Item $go $taken -Force } catch { continue }

    try {
        $request = @(Get-Content $taken -Encoding UTF8)
        if ((Get-Content (Join-Path $target 'deploy.id') -ErrorAction SilentlyContinue) -ne $request[0]) {
            Write-Log 'Refused: this Roda is not from the Prepare the update was made for. Run -Action Prepare.'
            Show-Result $false
            continue
        }

        # None when Roda crashed twice and Explorer took over, or Explorer was made the shell again
        $wasRunning = @(Get-RodaProcess $target | Where-Object { $_.CommandLine -notmatch '/watchdog=' })
        # /quit is an intended end: neither the watchdog nor Windows starts Roda again while its files are replaced
        if ($wasRunning) { Start-Process $exe '/quit' -Wait }

        $applied = $false
        try {
            for ($try = 1; ; $try++) {
                Stop-Roda $target   # what /quit left: a hung Roda, the watchdog, helpers
                try {
                    foreach ($f in $request | Select-Object -Skip 1) {
                        $old = Join-Path $target $f
                        if ($f -and (Test-Path $old)) { Remove-Item $old -Force }
                    }
                    Expand-Archive -Path $zip -DestinationPath $target -Force
                    break
                }
                catch { if ($try -ge 20) { throw }; Start-Sleep -Milliseconds 500 }
            }
            Remove-Item $zip, $taken -Force
            Write-Log 'Update applied'
            $applied = $true
        }
        catch { Write-Log "FAILED, files may be partly replaced (run Update again): $($_.Exception.Message)" }

        if ($wasRunning) {
            # As the watchdog restarts Roda (/restart=true: no second run of the start-up programs), with a watchdog again
            $shell = Start-Process $exe '/restart=true' -PassThru
            Start-Process $exe "/watchdog=$($shell.Id)"
            Show-Result ($applied -and (Wait-RodaReady $shell.StartTime))
        } else {
            Write-Log 'No Roda was running: restarting Windows, so it starts as the shell'
            if ($applied) { Set-Content -Path $announce -Value '' } else { Show-Result $false }
            & shutdown.exe /r /t 0
        }
    }
    catch { Write-Log "FAILED: $($_.Exception.Message)" }
}
