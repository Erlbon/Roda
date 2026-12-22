<#
.SYNOPSIS
    Prepares, collects from and restores the Windows 11 Hyper-V VM for the Roda shell test (docs/vm-shell-test.md).

.DESCRIPTION
    Runs on the host, in an elevated Windows PowerShell or PowerShell 7 with the Hyper-V module.
    Prepare and Update need no password: they copy with Copy-VMFile. Collect, Explorer and Tailscaled talk to
    the VM through PowerShell Direct, which needs the test user's password: Windows refuses it for a user without one.

    -Action Prepare   Checkpoint the VM, copy Roda and the in-VM scripts to C:\RodaTest with Copy-VMFile (no password),
                      and restart it; returns when Roda is ready in the VM. At the test user's sign-in Prepare-InVm.ps1 unpacks Roda, makes it the user's
                      logon shell (HKCU Winlogon "Shell", the value Roda.exe /makeshell writes) and restarts; the
                      automatic sign-in after that starts Roda. Nothing else in the VM changes. -NoRestart leaves the restart to you.
    -Action Update    After a Prepare: copy only the files of -RodaFolder that differ from what Prepare put in the VM.
                      Watch-InVm.ps1 there ends Roda, swaps them in and starts it again; Windows is not restarted.
                      Returns when Roda is ready with them.
                      A change to these scripts, or to how Roda starts at sign-in, still needs Prepare.
    -Action Collect   Copy C:\RodaTest\results back to the host, into .\results\<VM name>.
    -Action Restore   Revert the VM to the checkpoint Prepare made. Asks first: everything since Prepare is lost.
    -Action Explorer  Make Explorer the test user's shell again without reverting (Roda.exe /explorershell's change).
    -Action Tailscaled
                      For the tailscaled side-by-side test (docs/vm-tailscaled-test.md): checkpoint the VM as
                      "Before tailscaled test", copy Test-Tailscaled.ps1 to C:\RodaTest and the -TailscaledFolder
                      (tailscaled.exe, tailscale.exe, wintun.dll, the official Tailscale .msi) to C:\RodaTest\tailscaled.
                      Roda itself is not copied and the shell is not changed. Restore with
                      -Action Restore -CheckpointName 'Before tailscaled test'.

.EXAMPLE
    .\Host-RodaVm.ps1 -Action Prepare -VMName Win11-Roda -RodaFolder <publish folder> -TestUser <the user's folder under C:\Users in the VM>
.EXAMPLE
    .\Host-RodaVm.ps1 -Action Update -VMName Win11-Roda -RodaFolder <publish folder>
.EXAMPLE
    .\Host-RodaVm.ps1 -Action Tailscaled -VMName Win11-Roda -TailscaledFolder <folder with the tailscale files>
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Prepare', 'Update', 'Collect', 'Restore', 'Explorer', 'Tailscaled')][string]$Action,
    [Parameter(Mandatory)][string]$VMName,
    # The folder holding Roda.exe and its files (a publish folder); needed for Prepare and Update.
    [string]$RodaFolder,
    # The folder with tailscaled.exe, tailscale.exe, wintun.dll and the official .msi; needed for Tailscaled only.
    [string]$TailscaledFolder,
    # The test user in the VM; asked for when not given.
    [pscredential]$Credential,
    [string]$CheckpointName = 'Before Roda shell test',
    # Default: .\results beside this script (set below: Windows PowerShell 5.1 leaves $PSScriptRoot empty in param defaults)
    [string]$ResultsFolder,
    # Prepare: the test user's name in the VM, as its folder under C:\Users (its Startup folder is used); required, since
    # a wrong one puts the starter in another profile and Prepare then waits for nothing. And whether to leave the VM running as it is
    [string]$TestUser,
    [switch]$NoRestart
)

$ErrorActionPreference = 'Stop'
if (-not $ResultsFolder) { $ResultsFolder = Join-Path $PSScriptRoot 'results' }
$GuestRoot = 'C:\RodaTest'
$WinlogonKey = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon'

function Get-TestSession {
    if (-not $script:Credential) { $script:Credential = Get-Credential -Message "The test user in VM '$VMName'" }
    New-PSSession -VMName $VMName -Credential $script:Credential
}

function Get-RodaHashes {
    if (-not $RodaFolder -or -not (Test-Path (Join-Path $RodaFolder 'Roda.exe'))) {
        throw "-RodaFolder must be a folder with Roda.exe in it."
    }
    $full = (Resolve-Path $RodaFolder).ProviderPath.TrimEnd('\')
    $hashes = @{}
    foreach ($f in Get-ChildItem $full -Recurse -File) {
        $hashes[$f.FullName.Substring($full.Length + 1)] = (Get-FileHash $f.FullName).Hash
    }
    $hashes
}

function Save-Record($path, $hashes) {
    New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
    $hashes.GetEnumerator() | ForEach-Object { [pscustomobject]@{ Path = $_.Key; Hash = $_.Value } } |
        Export-Csv -Path $path -NoTypeInformation -Encoding UTF8
}

# Prepare records what it put in the VM on the host, in a file named by a new id, and puts that id in the VM's Roda
# folder. Update sends the id along; Watch-InVm.ps1 refuses when the folder holds another: after a restore to before
# that Prepare, or a Prepare by an older copy of these scripts. Update empties the hash of every file it sends, so that
# file is sent every time after: also after a restore to a later checkpoint, or a failed apply.
$RecordFolder = 'RodaDeploy'

function Copy-ToVm($from, $to) {
    Write-Host "Copying to $to ..."
    Copy-VMFile -VM $vm -SourcePath $from -DestinationPath $to -FileSource Host -CreateFullPath -Force
}

# The way back from the VM without a password: Watch-InVm.ps1 puts a square in the middle of its screen (magenta: Roda
# is ready; yellow: it failed), read here from Hyper-V's thumbnail of that screen
function Get-VMMark {
    try {
        $ns = 'root\virtualization\v2'
        $system = Get-CimInstance -Namespace $ns -ClassName Msvm_ComputerSystem -Filter "ElementName='$VMName'"
        $settings = Get-CimAssociatedInstance $system -ResultClassName Msvm_VirtualSystemSettingData |
            Where-Object VirtualSystemType -eq 'Microsoft:Hyper-V:System:Realized'
        $service = Get-CimInstance -Namespace $ns -ClassName Msvm_VirtualSystemManagementService
        $data = (Invoke-CimMethod -InputObject $service -MethodName GetVirtualSystemThumbnailImage -Arguments @{
                TargetSystem = [ciminstance]$settings; WidthPixels = [uint16]160; HeightPixels = [uint16]120 }).ImageData
    }
    catch { return }   # no screen while Windows restarts
    if (-not $data) { return }
    $middle = [BitConverter]::ToUInt16([byte[]]$data, (60 * 160 + 80) * 2)   # 16 bits a pixel, RGB 5-6-5
    if ($middle -eq 0xF81F) { 'ready' } elseif ($middle -eq 0xFFE0) { 'failed' }
}

function Wait-Roda($seconds) {
    Write-Host 'Waiting for Roda ...'
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (-not ($mark = Get-VMMark)) {
        if ($timer.Elapsed.TotalSeconds -gt $seconds) {
            throw "No sign from $VMName in $seconds s: look at its screen, and at the logs in $GuestRoot there."
        }
        Start-Sleep -Milliseconds 500
    }
    if ($mark -eq 'failed') {
        throw "The VM says it failed: see $GuestRoot\update.log there. If it holds another build than the last Prepare, run -Action Prepare."
    }
    while (Get-VMMark) { Start-Sleep -Milliseconds 500 }   # until the square is gone from the screen
    Write-Host "Roda is ready in $VMName."
}

$vm = Get-VM -Name $VMName
if ($vm.State -ne 'Running' -and $Action -ne 'Restore') { throw "VM '$VMName' is $($vm.State); start it and sign in once first." }

switch ($Action) {
    'Prepare' {
        if (-not $TestUser) { throw "-TestUser is needed for Prepare: the test user's folder name under C:\Users in $VMName." }
        $hashes = Get-RodaHashes
        # A second Prepare keeps the first checkpoint: two of one name break Restore
        if (Get-VMSnapshot -VM $vm -Name $CheckpointName -ErrorAction SilentlyContinue) {
            Write-Host "Checkpoint '$CheckpointName' of $VMName is there already; kept."
        } else {
            Write-Host "Checkpoint '$CheckpointName' of $VMName ..."
            Checkpoint-VM -VM $vm -SnapshotName $CheckpointName
        }

        # No password (MSJW, 12 Dec 2026): Copy-VMFile goes through Hyper-V's guest services. Prepare-InVm.ps1 runs at the
        # test user's next sign-in (a starter in their Startup folder), unpacks Roda and sets their Shell value.
        # By id: the service's name follows the host's language ("Grensesnitt for gjestetjeneste" on a Norwegian one)
        Get-VMIntegrationService -VM $vm | Where-Object Id -like '*\6C09BB55-D683-4DA0-8931-C9BF705F6480' | Enable-VMIntegrationService
        $zip = Join-Path ([IO.Path]::GetTempPath()) "Roda-$VMName.zip"
        Write-Host "Packing $RodaFolder ..."
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Compress-Archive -Path (Join-Path $RodaFolder '*') -DestinationPath $zip -CompressionLevel Fastest
        $starter = Join-Path ([IO.Path]::GetTempPath()) "Roda-test-prepare-$VMName.cmd"
        Set-Content -Path $starter -Encoding Ascii -Value "@powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File $GuestRoot\Prepare-InVm.ps1"
        $startup = "C:\Users\$TestUser\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Roda-test-prepare.cmd"
        $id = [guid]::NewGuid().ToString('N')
        $idFile = Join-Path ([IO.Path]::GetTempPath()) "Roda-test-deploy-$VMName.id"
        Set-Content -Path $idFile -Encoding Ascii -Value $id
        Copy-ToVm $idFile "$GuestRoot\deploy.id"
        Copy-ToVm $zip "$GuestRoot\Roda.zip"
        foreach ($script in 'Common-InVm.ps1', 'Prepare-InVm.ps1', 'Watch-InVm.ps1', 'Test-RodaShell.ps1') {
            Copy-ToVm (Join-Path $PSScriptRoot $script) "$GuestRoot\$script"
        }
        Copy-ToVm $starter $startup
        Remove-Item $zip, $starter, $idFile -Force

        # One record a VM: an older Prepare's does not fit any more
        Remove-Item (Join-Path $vm.Path "$RecordFolder\*.csv") -ErrorAction SilentlyContinue
        Save-Record (Join-Path $vm.Path "$RecordFolder\$id.csv") $hashes

        if ($NoRestart) {
            Write-Host 'Copied. At the test user''s next sign-in Roda is unpacked and made the shell; that sign-in ends by restarting Windows.'
        } else {
            Write-Host "Restarting ${VMName}: the sign-in after it prepares Roda and restarts, the one after that starts Roda."
            # -Type Reboot asks Windows in the VM to restart; the default is a hard reset, which can lose the files just
            # copied before the VM has written them to its disk.
            Restart-VM -VM $vm -Type Reboot -Force
            Wait-Roda 600
        }
        Write-Host "Log in the VM: $GuestRoot\prepare.log. Then run in a PowerShell window there:"
        Write-Host "  powershell -ExecutionPolicy Bypass -File $GuestRoot\Test-RodaShell.ps1"
        Write-Host '(Win+R works if the Programs menu does not; Ctrl+Shift+Esc > Run new task also works.)'
    }
    'Update' {
        $record = Get-ChildItem (Join-Path $vm.Path "$RecordFolder\*.csv") -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $record) { throw "$VMName has not been prepared by this script: run -Action Prepare." }
        $known = @{}
        foreach ($row in Import-Csv $record.FullName) { $known[$row.Path] = $row.Hash }
        $now = Get-RodaHashes
        $send = @($now.Keys | Where-Object { $now[$_] -ne $known[$_] })
        $gone = @($known.Keys | Where-Object { -not $now.ContainsKey($_) })
        if (-not $send -and -not $gone) { Write-Host 'Nothing differs from what Prepare put in the VM.'; break }

        $zip = Join-Path ([IO.Path]::GetTempPath()) "Roda-update-$VMName.zip"
        $go = Join-Path ([IO.Path]::GetTempPath()) "Roda-update-$VMName.go"
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $folder = (Resolve-Path $RodaFolder).ProviderPath   # .NET does not know PowerShell's current folder
        $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
        try {
            foreach ($f in $send) {
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $folder $f), $f, 'Fastest')
            }
        }
        finally { $archive.Dispose() }
        [IO.File]::WriteAllLines($go, [string[]](@($record.BaseName) + $gone))

        foreach ($f in $send + $gone) { $known[$f] = '' }
        Save-Record $record.FullName $known
        Write-Host "$($send.Count) changed, $($gone.Count) to delete."
        Copy-ToVm $zip "$GuestRoot\update.zip"
        Copy-ToVm $go "$GuestRoot\update.go"   # last: it is what Watch-InVm.ps1 waits for
        Remove-Item $zip, $go -Force
        Wait-Roda 240
    }
    'Tailscaled' {
        foreach ($f in 'tailscaled.exe', 'tailscale.exe', 'wintun.dll') {
            if (-not $TailscaledFolder -or -not (Test-Path (Join-Path $TailscaledFolder $f))) {
                throw "-TailscaledFolder must hold $f (see docs/vm-tailscaled-test.md)."
            }
        }
        if (-not (Get-ChildItem $TailscaledFolder -Filter '*.msi')) {
            Write-Warning "No official Tailscale .msi in -TailscaledFolder: stages Alone and User work, Beside and Remove need it."
        }
        $cpName = 'Before tailscaled test'
        Write-Host "Checkpoint '$cpName' of $VMName ..."
        Checkpoint-VM -VM $vm -SnapshotName $cpName

        $s = Get-TestSession
        try {
            Invoke-Command -Session $s -ScriptBlock {
                param($root) New-Item -ItemType Directory -Force -Path "$root\tailscaled", "$root\results" | Out-Null
            } -ArgumentList $GuestRoot
            Copy-Item -ToSession $s -Path (Join-Path $TailscaledFolder '*') -Destination "$GuestRoot\tailscaled" -Recurse -Force
            Copy-Item -ToSession $s -Path (Join-Path $PSScriptRoot 'Test-Tailscaled.ps1') -Destination $GuestRoot -Force
        }
        finally { Remove-PSSession $s }

        Write-Host ''
        Write-Host 'Next, in the VM, one stage at a time (elevated window unless said otherwise):'
        Write-Host "  powershell -ExecutionPolicy Bypass -File $GuestRoot\Test-Tailscaled.ps1 -Stage Alone"
        Write-Host "  ... -Stage User      (in a NORMAL, not elevated, window)"
        Write-Host "  ... -Stage Beside"
        Write-Host "  ... -Stage User      (normal window again)"
        Write-Host "  ... -Stage Remove"
        Write-Host "Then: -Action Collect, and -Action Restore -CheckpointName '$cpName'."
    }
    'Collect' {
        $s = Get-TestSession
        try {
            $dest = Join-Path $ResultsFolder $VMName
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Copy-Item -FromSession $s -Path "$GuestRoot\results\*" -Destination $dest -Recurse -Force
            Write-Host "Results copied to $dest"
        }
        finally { Remove-PSSession $s }
    }
    'Explorer' {
        $s = Get-TestSession
        try {
            Invoke-Command -Session $s -ScriptBlock {
                param($key) Remove-ItemProperty -Path $key -Name Shell -ErrorAction SilentlyContinue
            } -ArgumentList $WinlogonKey
            Write-Host 'Explorer is the test user''s shell again from the next sign-in.'
        }
        finally { Remove-PSSession $s }
    }
    'Restore' {
        $cp = Get-VMSnapshot -VM $vm -Name $CheckpointName -ErrorAction SilentlyContinue | Sort-Object CreationTime | Select-Object -Last 1
        if (-not $cp) { throw "No checkpoint '$CheckpointName' on $VMName." }
        Write-Warning "Reverting $VMName to '$($cp.Name)' of $($cp.CreationTime). Everything in the VM since then is lost; collect the results first."
        Restore-VMSnapshot -VMSnapshot $cp   # asks for confirmation
    }
}
