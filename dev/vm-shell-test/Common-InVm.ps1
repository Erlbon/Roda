# Shared by Prepare-InVm.ps1 and Watch-InVm.ps1; the script that dot-sources this sets $log.
function Write-Log($text) { Add-Content -Path $log -Value ("{0:HH:mm:ss} {1}" -f (Get-Date), $text) }

function Get-RodaProcess($folder) {
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$folder\*" }
}

# The watchdog first: it would start a killed Roda again, and two kills within a minute bring Explorer
function Stop-Roda($folder) {
    $running = @(Get-RodaProcess $folder | Sort-Object { $_.CommandLine -notmatch '/watchdog=' })
    foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue }
    if ($running) {
        Wait-Process -Id $running.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
        Write-Log "Stopped $($running.Count) running from $folder"
    }
}
