<#
.SYNOPSIS
    Is an idle Roda within its limit? Run before each release (card 2698A; the limits: docs/ROADMAP.md, section 3af).

.DESCRIPTION
    Measures the running Roda.exe for a while and compares it with the written limits: thread switches a second (all
    threads, and the UI thread), the processor's share, what the wake-up counter names, and timers at 500 ms or faster.
    It reads only. Windows PowerShell 5.1.

    Before: put an empty file wake-trace.on beside Roda.exe and restart Roda (docs/action-centre-handover.md, "Counting
    what wakes an idle Roda"). Then leave the mouse and keyboard alone, with nothing of Roda's open. The script waits
    until Roda has run for five minutes. Delete the file and restart Roda afterwards.

    Exit code: 0 within the limit, 1 over it, 2 could not be measured (the reason is said). Over the limit with real
    network traffic meanwhile is 2: the network lights are drawn then. The figures are shown all the same.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File dev\idle-check\Test-IdleRoda.ps1
#>
[CmdletBinding()]
param(
    [int]$Seconds = 120
)

$ErrorActionPreference = 'Stop'

$limits = @{ All = 100; Ui = 80; Processor = 1.5; Causes = 30; TimerMs = 500 }
$settleMinutes = 5

function Exit-NotMeasured([string]$why) {
    Write-Host "NOT MEASURED: $why"
    exit 2
}

Add-Type -Namespace IdleCheck -Name Input -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
[DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
public static uint LastInput()
{
    var info = new LASTINPUTINFO { cbSize = 8 };
    GetLastInputInfo(ref info);
    return info.dwTime;
}
'@

# The watchdog and the MCP helper are Roda.exe too: the desktop is the one with the most threads.
$roda = Get-Process Roda -ErrorAction SilentlyContinue | Sort-Object { $_.Threads.Count } -Descending | Select-Object -First 1
if (-not $roda) { Exit-NotMeasured 'Roda is not running.' }
$trace = Join-Path (Split-Path $roda.Path) 'wake-trace.txt'
if (-not (Test-Path (Join-Path (Split-Path $roda.Path) 'wake-trace.on'))) {
    Exit-NotMeasured 'the wake-up counter is off. Put an empty file wake-trace.on beside Roda.exe and restart Roda.'
}
$uiThread = ($roda.Threads | Sort-Object StartTime | Select-Object -First 1).Id

$ready = $roda.StartTime.AddMinutes($settleMinutes)
if ($ready -gt (Get-Date)) {
    Write-Host ("Roda started {0:HH:mm:ss}; measuring from {1:HH:mm:ss}." -f $roda.StartTime, $ready)
    Start-Sleep -Seconds ([math]::Ceiling(($ready - (Get-Date)).TotalSeconds))
}

function Get-Switches {
    $switches = @{}
    Get-CimInstance Win32_PerfRawData_PerfProc_Thread -Filter "IDProcess = $($roda.Id)" |
        ForEach-Object { $switches[[int]$_.IDThread] = [long]$_.ContextSwitchesPersec }
    $switches
}

# Bytes in and out of every network adapter in use. Real traffic lights Roda's network lights (ActivityLed.RealTraffic), and a
# light that pulses is drawn: Roda is not idle then.
$realTraffic = 10000
function Get-Traffic {
    [Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
        Where-Object { $_.OperationalStatus -eq 'Up' -and $_.NetworkInterfaceType -ne 'Loopback' } |
        ForEach-Object { $bytes = $_.GetIPStatistics(); $bytes.BytesReceived; $bytes.BytesSent }
}

Write-Host ("{0:HH:mm:ss}: measuring Roda (process {1}) for {2} s. Leave the mouse and keyboard alone." -f (Get-Date), $roda.Id, $Seconds)
$linesBefore = if (Test-Path $trace) { @(Get-Content $trace -Encoding UTF8).Count } else { 0 }
$lastInput = [IdleCheck.Input]::LastInput()
$before = Get-Switches
$processor = $roda.TotalProcessorTime.TotalSeconds
$clock = [Diagnostics.Stopwatch]::StartNew()
$traffic = 0
$twoBack = $oneBack = @(Get-Traffic)
while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
    Start-Sleep -Seconds 1
    $now = @(Get-Traffic)
    # over two seconds: Roda's own seconds begin at other moments than these
    if ($now.Count -eq $twoBack.Count -and (0..($now.Count - 1) | Where-Object { $now[$_] - $twoBack[$_] -ge $realTraffic })) { $traffic++ }
    $twoBack = $oneBack
    $oneBack = $now
}
$after = Get-Switches
$took = $clock.Elapsed.TotalSeconds
$roda.Refresh()
if ($roda.HasExited) { Exit-NotMeasured 'Roda ended during the measurement.' }
$processor = ($roda.TotalProcessorTime.TotalSeconds - $processor) / $took * 100
if ([IdleCheck.Input]::LastInput() -ne $lastInput) { Exit-NotMeasured 'the mouse or keyboard was used during the measurement. Run it again.' }

# a thread that came or went meanwhile counts from nothing, or not at all: an idle Roda has few of them
$all = 0
foreach ($id in $after.Keys) { $all += $after[$id] - [long]$before[$id] }
$ui = $after[$uiThread] - $before[$uiThread]

# the counter's numbers are written in the PC's own number format
$reports = @(Get-Content $trace -Encoding UTF8 -ErrorAction SilentlyContinue | Select-Object -Skip ($linesBefore + 1))   # the first one began before the measurement
if (-not $reports) { Exit-NotMeasured "the wake-up counter wrote no report in $Seconds s. Was Roda restarted after wake-trace.on was made?" }
$causes = foreach ($line in $reports) {
    if ($line -match 'posted messages ([\d.,]+), sent messages [\d.,]+, dispatcher operations ([\d.,]+), WinEvents (\d+[.,]\d)') {
        ($Matches[1..3] | ForEach-Object { [double]::Parse($_.Replace(',', '.'), [cultureinfo]::InvariantCulture) } | Measure-Object -Sum).Sum
    }
}
$fast = @($reports | Select-String 'op timer (\d+)ms ([^ |]+)' -AllMatches | ForEach-Object Matches |
    Where-Object { [int]$_.Groups[1].Value -le $limits.TimerMs } | ForEach-Object { "$($_.Groups[2].Value) ($($_.Groups[1].Value) ms)" } | Sort-Object -Unique)

$rows = @(
    [pscustomobject]@{ What = 'Thread switches a second, all threads'; Measured = [math]::Round($all / $took, 1); Limit = $limits.All }
    [pscustomobject]@{ What = 'Thread switches a second, UI thread'; Measured = [math]::Round($ui / $took, 1); Limit = $limits.Ui }
    [pscustomobject]@{ What = 'Processor, percent of one core'; Measured = [math]::Round($processor, 2); Limit = $limits.Processor }
    [pscustomobject]@{ What = 'Causes a second the counter names'; Measured = [math]::Round(($causes | Measure-Object -Average).Average, 1); Limit = $limits.Causes }
    [pscustomobject]@{ What = "Timers at $($limits.TimerMs) ms or faster"; Measured = $fast.Count; Limit = 0 }
)
$rows | Format-Table What, Measured, Limit, @{ Name = 'Result'; Expression = { if ($_.Measured -gt $_.Limit) { 'OVER' } else { 'ok' } } } -AutoSize | Out-Host
if ($fast) { Write-Host "Fast timers: $($fast -join ', ')" }

Write-Host "Seconds with real network traffic: $traffic"

if ($rows | Where-Object { $_.Measured -gt $_.Limit }) {
    if ($traffic) { Exit-NotMeasured 'over the limit, but the network lights were lit by real traffic, so Roda was not idle. Run it again.' }
    Write-Host "OVER THE LIMIT. What woke Roda most: $trace"
    exit 1
}
Write-Host 'Within the limit.'
