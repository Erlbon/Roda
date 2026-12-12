<#
.SYNOPSIS
    Can Roda carry its own tailscaled beside an official Tailscale? Run inside the test VM (docs/vm-tailscaled-test.md).

.DESCRIPTION
    Windows PowerShell 5.1 (powershell.exe) inside the VM, one stage at a time. Every stage gathers facts and writes
    them to C:\RodaTest\results\tailscaled <date time> <stage>\ : results.json, results.md and raw\*.txt.
    Nothing here judges the result: the stages record what Windows and tailscaled did, for the build thread to decide.

      Alone    (elevated)      Roda's copy only: wintun.dll's signer, tailscaled as a service under Roda's own name
                               with its own adapter, pipe, state folder and port; did the flags reach the child
                               process; the local API commands as administrator (the baseline for User).
      User     (NOT elevated)  The same local API commands as an ordinary user, against every pipe that is up:
                               which are refused, which work.
      Beside   (elevated)      Installs the official Tailscale MSI quietly while Roda's copy runs: both services,
                               both adapters and their GUIDs, both pipes, then each service restarted in turn.
      Remove   (elevated)      Uninstalls the official Tailscale: does Roda's copy still run and get its adapter
                               back after a restart; is the Wintun driver still there.
      Clean    (elevated)      Removes Roda's test service and state folder (or restore the VM's checkpoint).

    Order: Alone, User, Beside, User again, Remove. Run Clean, or restore the checkpoint, when done.

    The folder (default C:\RodaTest\tailscaled) holds tailscaled.exe and tailscale.exe built from an upstream tag,
    wintun.dll as downloaded from wintun.net (amd64), and for Beside the official Tailscale .msi.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File C:\RodaTest\Test-Tailscaled.ps1 -Stage Alone
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Alone', 'User', 'Beside', 'Remove', 'Clean')][string]$Stage,
    [string]$Folder = 'C:\RodaTest\tailscaled',
    [string]$ResultsRoot = 'C:\RodaTest\results',
    # Roda's copy: everything that would clash with the official install gets a name of its own.
    [string]$ServiceName = 'RodaTailscale',
    [string]$TunName = 'RodaTail',
    [string]$PipeName = '\\.\pipe\ProtectedPrefix\Administrators\Roda\tailscaled',
    [string]$StateDir = (Join-Path $env:ProgramData 'RodaTailscale'),
    [int]$Port = 41642,
    # A login server that cannot exist (.invalid is reserved), so a login attempt never reaches a real tailnet:
    # the answer tells "refused" apart from "could not reach the server".
    [string]$LoginServer = 'https://headscale.invalid',
    # Seconds to wait after a service start or an install before looking.
    [int]$Settle = 15
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') { throw 'Run this in Windows PowerShell 5.1 (powershell.exe).' }

$OfficialService = 'Tailscale'
$OfficialPipe = '\\.\pipe\ProtectedPrefix\Administrators\Tailscale\tailscaled'
$OfficialCli = Join-Path $env:ProgramFiles 'Tailscale\tailscale.exe'
$OwnDaemon = Join-Path $Folder 'tailscaled.exe'
$OwnCli = Join-Path $Folder 'tailscale.exe'
$OwnWintun = Join-Path $Folder 'wintun.dll'

$elevated = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if ($Stage -eq 'User' -and $elevated) { throw 'Stage User must run in a normal (not elevated) PowerShell window.' }
if ($Stage -ne 'User' -and -not $elevated) { throw "Stage $Stage must run in an elevated PowerShell window." }

$stamp = Get-Date -Format 'yyyy-MM-dd HHmm'
$OutDir = Join-Path $ResultsRoot "tailscaled $stamp $Stage"
$RawDir = Join-Path $OutDir 'raw'
New-Item -ItemType Directory -Force -Path $RawDir | Out-Null

$Results = New-Object System.Collections.Generic.List[object]
$rawCount = 0

# ---------------------------------------------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------------------------------------------

function Add-Result([string]$Id, [string]$What, [string]$Outcome, [string]$Detail) {
    # Outcome: ok, fail, refused, error, info
    $r = [pscustomobject]@{ Id = $Id; Stage = $Stage; Elevated = $elevated; What = $What; Outcome = $Outcome; Detail = $Detail }
    $Results.Add($r)
    $colour = switch ($Outcome) { 'ok' { 'Green' } 'fail' { 'Red' } 'refused' { 'Yellow' } 'error' { 'Magenta' } default { 'Gray' } }
    Write-Host ("[{0}] {1,-8} {2}" -f $Id, $Outcome, $What) -ForegroundColor $colour
    if ($Detail) { Write-Host ("           {0}" -f ($Detail -replace "`n", "`n           ")) }
}

function Save-Raw([string]$Name, [string]$Text) {
    $script:rawCount++
    $file = Join-Path $RawDir ('{0:00} {1}.txt' -f $script:rawCount, ($Name -replace '[\\/:*?"<>|]', '_'))
    Set-Content -Path $file -Value $Text -Encoding UTF8
}

function Join-Args([string[]]$ArgList) {
    ($ArgList | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
}

# Runs a program with a time limit; returns exit code, output and error text.
function Invoke-Exe([string]$Exe, [string[]]$ArgList, [int]$TimeoutSec = 40) {
    $out = [IO.Path]::GetTempFileName(); $err = [IO.Path]::GetTempFileName()
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList (Join-Args $ArgList) -NoNewWindow -PassThru `
            -RedirectStandardOutput $out -RedirectStandardError $err
        $null = $p.Handle   # keeps the exit code readable in 5.1
        $timedOut = -not $p.WaitForExit($TimeoutSec * 1000)
        if ($timedOut) { try { $p.Kill() } catch { } }
        [pscustomobject]@{
            Command  = "$Exe $(Join-Args $ArgList)"
            ExitCode = if ($timedOut) { $null } else { $p.ExitCode }
            TimedOut = $timedOut
            Out      = (Get-Content $out -Raw -ErrorAction SilentlyContinue)
            Err      = (Get-Content $err -Raw -ErrorAction SilentlyContinue)
        }
    }
    finally { Remove-Item $out, $err -ErrorAction SilentlyContinue }
}

function Format-Run($r) {
    "> $($r.Command)`nexit: $(if ($r.TimedOut) { 'timed out' } else { $r.ExitCode })`n--- out`n$($r.Out)`n--- err`n$($r.Err)"
}

function Get-Pipes {
    try { [IO.Directory]::GetFiles('\\.\pipe\') } catch { (Get-ChildItem '\\.\pipe\').FullName }
}

function Test-Pipe([string]$Pipe) {
    [bool](Get-Pipes | Where-Object { $_ -eq $Pipe })
}

function Get-TsAdapters {
    Get-NetAdapter -IncludeHidden -ErrorAction SilentlyContinue |
        Where-Object { $_.InterfaceDescription -match 'Tailscale|Wintun' -or $_.Name -in @($TunName, 'Tailscale') } |
        Select-Object Name, InterfaceDescription, InterfaceGuid, Status, ifIndex
}

function Get-TsProcesses {
    Get-CimInstance Win32_Process -Filter "Name='tailscaled.exe'" -ErrorAction SilentlyContinue |
        Select-Object ProcessId, ParentProcessId, CommandLine
}

function Get-WintunDrivers {
    $r = Invoke-Exe "$env:SystemRoot\System32\pnputil.exe" @('/enum-drivers')
    # Keep the blocks that mention wintun
    $blocks = ($r.Out -split "(\r?\n){2,}") | Where-Object { $_ -match 'wintun' }
    ($blocks -join "`n`n").Trim()
}

# One look at everything that can clash: services, adapters, pipes, processes, the Wintun driver.
function Record-State([string]$Id, [string]$When) {
    $svc = Get-Service -Name $ServiceName, $OfficialService -ErrorAction SilentlyContinue |
        ForEach-Object { "$($_.Name): $($_.Status)" }
    $ad = Get-TsAdapters | ForEach-Object { "$($_.Name) | $($_.InterfaceDescription) | $($_.InterfaceGuid) | $($_.Status)" }
    $pipes = Get-Pipes | Where-Object { $_ -match 'tailscale|Roda' }
    $procs = Get-TsProcesses | ForEach-Object { "pid $($_.ProcessId) (parent $($_.ParentProcessId)): $($_.CommandLine)" }
    $drv = Get-WintunDrivers

    $guids = @(Get-TsAdapters | ForEach-Object { $_.InterfaceGuid })
    $dupGuid = ($guids | Group-Object | Where-Object Count -gt 1 | ForEach-Object Name) -join ', '

    $text = @(
        "Services:`n  " + (($svc | Out-String).Trim() -replace "`n", "`n  ")
        "Adapters (name | description | GUID | status):`n  " + (($ad | Out-String).Trim() -replace "`n", "`n  ")
        "Pipes:`n  " + (($pipes | Out-String).Trim() -replace "`n", "`n  ")
        "tailscaled processes:`n  " + (($procs | Out-String).Trim() -replace "`n", "`n  ")
        "Wintun driver (pnputil):`n  " + ($drv -replace "`n", "`n  ")
    ) -join "`n"
    Save-Raw "state $When" $text
    Add-Result $Id "State $When" 'info' $text
    if ($dupGuid) { Add-Result "$Id-guid" "Two adapters share a GUID $When" 'fail' $dupGuid }
}

# The daemon's state through one pipe: BackendState and this machine's tailnet addresses.
function Record-Status([string]$Id, [string]$Cli, [string]$Pipe, [string]$Label) {
    if (-not (Test-Path $Cli)) { Add-Result $Id "Status of $Label" 'info' "No CLI at $Cli"; return }
    if (-not (Test-Pipe $Pipe)) { Add-Result $Id "Status of $Label" 'fail' "Pipe not there: $Pipe"; return }
    $r = Invoke-Exe $Cli @("--socket=$Pipe", 'status', '--json')
    Save-Raw "status $Label" (Format-Run $r)
    if ($r.ExitCode -eq 0 -and $r.Out) {
        try {
            $j = $r.Out | ConvertFrom-Json
            Add-Result $Id "Status of $Label" 'ok' ("BackendState {0}; version {1}; addresses {2}" -f $j.BackendState, $j.Version, (($j.Self.TailscaleIPs) -join ' '))
        }
        catch { Add-Result $Id "Status of $Label" 'error' "Answer is not JSON: $($r.Out.Substring(0, [Math]::Min(300, $r.Out.Length)))" }
    }
    else { Add-Result $Id "Status of $Label" 'error' ("exit {0}: {1}" -f $r.ExitCode, ($r.Err + $r.Out).Trim()) }
}

# The local API commands Roda's network item needs, through one pipe. Run elevated (Alone) and as an ordinary user
# (User): the difference is the list of operations that need administrator.
function Record-LocalApi([string]$IdPrefix, [string]$Cli, [string]$Pipe, [string]$Label) {
    if (-not (Test-Pipe $Pipe)) { Add-Result "$IdPrefix" "Local API through $Label" 'info' "Pipe not there, skipped: $Pipe"; return }
    $sock = "--socket=$Pipe"
    $cmds = [ordered]@{
        'status'         = @($sock, 'status', '--json')
        'prefs'          = @($sock, 'debug', 'prefs')
        'set hostname'   = @($sock, 'set', '--hostname=roda-vm-test')
        'down'           = @($sock, 'down')
        'login'          = @($sock, 'login', "--login-server=$LoginServer", '--timeout=15s')
        'unattended on'  = @($sock, 'set', '--unattended=true')
        'unattended off' = @($sock, 'set', '--unattended=false')
    }
    $n = 0
    foreach ($name in $cmds.Keys) {
        $n++
        $r = Invoke-Exe $Cli $cmds[$name] 45
        Save-Raw "localapi $Label $name" (Format-Run $r)
        $msg = (($r.Err + ' ' + $r.Out) -replace '\s+', ' ').Trim()
        $outcome =
            if ($r.ExitCode -eq 0) { 'ok' }
            elseif ($msg -match 'access is denied|access denied|elevat|administrator|not allowed|permission|in use by|does not belong') { 'refused' }
            else { 'error' }
        if ($msg.Length -gt 400) { $msg = $msg.Substring(0, 400) + ' ...' }
        Add-Result ('{0}{1:00}' -f $IdPrefix, $n) "$name through $Label" $outcome $(if ($r.TimedOut) { 'timed out' } else { "exit $($r.ExitCode): $msg" })
    }
}

function Wait-Settle([string]$Why) {
    Write-Host "Waiting $Settle s: $Why ..." -ForegroundColor DarkGray
    Start-Sleep -Seconds $Settle
}

function Record-Events([string]$Id, [datetime]$Since) {
    $ev = Get-WinEvent -FilterHashtable @{ LogName = 'Application', 'System'; StartTime = $Since } -ErrorAction SilentlyContinue |
        Where-Object { $_.ProviderName -match 'Tailscale|Service Control Manager|MsiInstaller|wintun' } |
        Select-Object -First 40 |
        ForEach-Object { "{0:HH:mm:ss} {1} [{2}] {3}" -f $_.TimeCreated, $_.ProviderName, $_.LevelDisplayName, ($_.Message -replace '\s+', ' ') }
    $text = ($ev | Out-String).Trim()
    Save-Raw "events $Id" $text
    if ($text) { Add-Result $Id 'Events (Tailscale, services, installer, Wintun)' 'info' $text }
}

function Get-OfficialProductCode {
    $keys = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    Get-ItemProperty $keys -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -like 'Tailscale*' -and $_.WindowsInstaller -eq 1 } |
        Select-Object -First 1 -ExpandProperty PSChildName
}

function Save-Results {
    $Results | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $OutDir 'results.json') -Encoding UTF8
    $md = New-Object System.Text.StringBuilder
    [void]$md.AppendLine("# tailscaled side by side: stage $Stage, $stamp")
    [void]$md.AppendLine('')
    [void]$md.AppendLine("Elevated: $elevated. Roda's copy: service $ServiceName, adapter $TunName, pipe ``$PipeName``, port $Port.")
    [void]$md.AppendLine('')
    [void]$md.AppendLine('| Id | Outcome | What | Detail |')
    [void]$md.AppendLine('| --- | --- | --- | --- |')
    foreach ($r in $Results) {
        $d = ($r.Detail -replace '\|', '\|' -replace "\r?\n", '<br>')
        [void]$md.AppendLine("| $($r.Id) | $($r.Outcome) | $($r.What) | $d |")
    }
    Set-Content (Join-Path $OutDir 'results.md') $md.ToString() -Encoding UTF8
    Write-Host ''
    Write-Host "Results: $OutDir" -ForegroundColor Cyan
}

# ---------------------------------------------------------------------------------------------------------------
# Stages
# ---------------------------------------------------------------------------------------------------------------

try {
    switch ($Stage) {

        'Alone' {
            foreach ($f in $OwnDaemon, $OwnCli, $OwnWintun) { if (-not (Test-Path $f)) { throw "Missing: $f (see docs/vm-tailscaled-test.md)" } }
            if (Get-Service $OfficialService -ErrorAction SilentlyContinue) {
                Add-Result 'A00' 'Official Tailscale already installed' 'fail' 'Stage Alone expects no official install: restore the checkpoint first.'
                break
            }

            # A01 who signed what Roda would ship
            foreach ($f in $OwnWintun, $OwnDaemon) {
                $s = Get-AuthenticodeSignature $f
                $subject = if ($s.SignerCertificate) { $s.SignerCertificate.Subject } else { '(none)' }
                $ver = (Get-Item $f).VersionInfo
                Add-Result 'A01' "Signature of $(Split-Path $f -Leaf)" 'info' ("{0}; signer {1}; file version {2}; product {3}" -f $s.Status, $subject, $ver.FileVersion, $ver.ProductName)
            }
            $v = Invoke-Exe $OwnCli @('version')
            Add-Result 'A02' 'Version of the CLI' 'info' (($v.Out + $v.Err) -replace '\s+', ' ').Trim()

            Record-State 'A03' 'before'

            # A04 Roda's copy as a service of its own
            New-Item -ItemType Directory -Force -Path $StateDir | Out-Null
            $bin = '"{0}" --tun={1} --socket={2} --statedir="{3}" --port={4}' -f $OwnDaemon, $TunName, $PipeName, $StateDir, $Port
            New-Service -Name $ServiceName -BinaryPathName $bin -DisplayName 'Roda Tailscale (test)' -StartupType Manual | Out-Null
            Add-Result 'A04' "Service $ServiceName created" 'info' $bin
            $since = Get-Date
            try { Start-Service $ServiceName } catch { Add-Result 'A05' "Start $ServiceName" 'fail' $_.Exception.Message }
            Wait-Settle 'service start'
            $st = (Get-Service $ServiceName).Status
            Add-Result 'A05' "$ServiceName runs under its own name" $(if ($st -eq 'Running') { 'ok' } else { 'fail' }) "Status: $st"

            # A06 did the flags reach the child process (/subproc)?
            $procs = Get-TsProcesses
            $child = $procs | Where-Object { $_.CommandLine -match '/subproc' }
            $flagsInChild = $child -and ($child.CommandLine -match [regex]::Escape("--tun=$TunName"))
            Add-Result 'A06' 'The flags reach the child process' $(if ($flagsInChild) { 'ok' } elseif ($child) { 'fail' } else { 'info' }) (($procs | ForEach-Object { $_.CommandLine }) -join "`n")

            $ad = Get-TsAdapters
            Add-Result 'A07' "Adapter named $TunName" $(if ($ad | Where-Object Name -eq $TunName) { 'ok' } else { 'fail' }) (($ad | ForEach-Object { "$($_.Name) $($_.InterfaceGuid) $($_.Status)" }) -join "`n")
            Add-Result 'A08' 'Pipe under Roda''s own name' $(if (Test-Pipe $PipeName) { 'ok' } else { 'fail' }) ((Get-Pipes | Where-Object { $_ -match 'tailscale|Roda' }) -join "`n")
            Add-Result 'A09' 'State folder used' $(if (Get-ChildItem $StateDir -ErrorAction SilentlyContinue) { 'ok' } else { 'fail' }) ((Get-ChildItem $StateDir -Recurse -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName }) -join "`n")

            Record-Status 'A10' $OwnCli $PipeName 'Roda''s copy'
            Record-LocalApi 'A2' $OwnCli $PipeName 'Roda''s copy (elevated)'
            Record-Events 'A30' $since
            Record-State 'A31' 'after'
            Write-Host ''
            Write-Host 'Next: in a NORMAL (not elevated) PowerShell window, run -Stage User.' -ForegroundColor Cyan
        }

        'User' {
            $any = $false
            if (Test-Pipe $PipeName) { $any = $true; Record-Status 'U01' $OwnCli $PipeName 'Roda''s copy'; Record-LocalApi 'U1' $OwnCli $PipeName 'Roda''s copy (user)' }
            if (Test-Pipe $OfficialPipe) {
                $any = $true
                # The official CLI where it is there, so a version mismatch between CLI and daemon is not the answer
                $cli = if (Test-Path $OfficialCli) { $OfficialCli } else { $OwnCli }
                Record-Status 'U02' $cli $OfficialPipe 'the official service'
                Record-LocalApi 'U2' $cli $OfficialPipe 'the official service (user)'
            }
            if (-not $any) { Add-Result 'U00' 'No tailscaled pipe is up' 'fail' 'Run -Stage Alone (or Beside) first.' }
        }

        'Beside' {
            $msi = Get-ChildItem $Folder -Filter '*.msi' -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $msi) { throw "No official Tailscale .msi in $Folder (see docs/vm-tailscaled-test.md)" }
            if ((Get-Service $ServiceName -ErrorAction SilentlyContinue).Status -ne 'Running') {
                Add-Result 'B00' "$ServiceName is not running" 'info' 'Stage Beside is meant to run after Alone, with Roda''s copy up.'
            }
            Record-State 'B01' 'before the official install'

            $since = Get-Date
            $log = Join-Path $OutDir 'msi-install.log'
            $r = Invoke-Exe "$env:SystemRoot\System32\msiexec.exe" @('/i', $msi.FullName, '/qn', '/norestart', '/l*v', $log) 600
            Add-Result 'B02' "Install $($msi.Name) quietly" $(if ($r.ExitCode -in 0, 3010) { 'ok' } else { 'fail' }) "exit $($r.ExitCode) (3010: restart wanted). Log: msi-install.log"
            Wait-Settle 'official install'

            Record-State 'B03' 'with both installed'
            Record-Status 'B04' $OwnCli $PipeName 'Roda''s copy'
            Record-Status 'B05' $OfficialCli $OfficialPipe 'the official service'

            # Each service restarted in turn: does either take the other's adapter, pipe or driver?
            foreach ($svc in $ServiceName, $OfficialService) {
                if (-not (Get-Service $svc -ErrorAction SilentlyContinue)) { continue }
                try { Restart-Service $svc -Force } catch { Add-Result 'B06' "Restart $svc" 'fail' $_.Exception.Message }
                Wait-Settle "restart of $svc"
                Record-State 'B06' "after restarting $svc"
                Record-Status 'B07' $OwnCli $PipeName 'Roda''s copy'
                Record-Status 'B08' $OfficialCli $OfficialPipe 'the official service'
            }
            Record-Events 'B30' $since
            Write-Host ''
            Write-Host 'Next: run -Stage User again in a normal window, then -Stage Remove elevated.' -ForegroundColor Cyan
        }

        'Remove' {
            $code = Get-OfficialProductCode
            if (-not $code) { Add-Result 'R00' 'No official Tailscale install found' 'fail' 'Run -Stage Beside first.'; break }
            Record-State 'R01' 'before uninstalling the official Tailscale'
            $since = Get-Date
            $log = Join-Path $OutDir 'msi-uninstall.log'
            $r = Invoke-Exe "$env:SystemRoot\System32\msiexec.exe" @('/x', $code, '/qn', '/norestart', '/l*v', $log) 600
            Add-Result 'R02' 'Uninstall the official Tailscale quietly' $(if ($r.ExitCode -in 0, 3010) { 'ok' } else { 'fail' }) "exit $($r.ExitCode). Log: msi-uninstall.log"
            Wait-Settle 'uninstall'

            Record-State 'R03' 'after the uninstall'
            $st = (Get-Service $ServiceName -ErrorAction SilentlyContinue).Status
            Add-Result 'R04' "$ServiceName still runs" $(if ($st -eq 'Running') { 'ok' } else { 'fail' }) "Status: $st"
            Record-Status 'R05' $OwnCli $PipeName 'Roda''s copy'

            # The real question: after a restart, can Roda's copy make its adapter again?
            try { Restart-Service $ServiceName -Force } catch { Add-Result 'R06' "Restart $ServiceName" 'fail' $_.Exception.Message }
            Wait-Settle "restart of $ServiceName"
            $ad = Get-TsAdapters | Where-Object Name -eq $TunName
            Add-Result 'R06' "Adapter $TunName back after a restart" $(if ($ad) { 'ok' } else { 'fail' }) (($ad | ForEach-Object { "$($_.Name) $($_.InterfaceGuid) $($_.Status)" }) -join "`n")
            Record-Status 'R07' $OwnCli $PipeName 'Roda''s copy'
            Record-Events 'R30' $since
            Record-State 'R31' 'at the end'
        }

        'Clean' {
            if (Get-Service $ServiceName -ErrorAction SilentlyContinue) {
                Stop-Service $ServiceName -Force -ErrorAction SilentlyContinue
                $r = Invoke-Exe "$env:SystemRoot\System32\sc.exe" @('delete', $ServiceName)
                Add-Result 'C01' "Delete service $ServiceName" $(if ($r.ExitCode -eq 0) { 'ok' } else { 'fail' }) ($r.Out -replace '\s+', ' ').Trim()
            }
            if (Test-Path $StateDir) { Remove-Item $StateDir -Recurse -Force; Add-Result 'C02' "Remove $StateDir" 'ok' '' }
            Record-State 'C03' 'after cleaning'
        }
    }
}
catch {
    Add-Result 'X' 'The stage stopped' 'fail' ($_ | Out-String).Trim()
}
finally {
    Save-Results
}
