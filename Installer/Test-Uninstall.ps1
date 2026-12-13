# Removes ticked folders with Roda.nsi's own un.RemoveFolder and un.DropSpokeRecords, in a throwaway folder under TEMP
# and a throwaway registry key. Roda's real uninstaller closes the running Roda, so it is never run for this.
$ErrorActionPreference = 'Stop'

$makensis = (Get-Command makensis -ErrorAction SilentlyContinue).Source
if (-not $makensis) { $makensis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
$root = Join-Path ([IO.Path]::GetTempPath()) "roda-uninstall-test-$PID"
$key = "Software\RodaUninstallTest-$PID"
$roda = "$root\Roda"
$outside = "$root\outside"

function Assert($condition, $what) { if (-not $condition) { throw "FAILED: $what" } }
function New-TestFile($path) { New-Item -ItemType File $path -Force | Out-Null }
function Set-Record($name, $folder) {
    New-Item "HKCU:\$key\Spokes\$name" -Force | Out-Null
    Set-ItemProperty "HKCU:\$key\Spokes\$name" Folder $folder
}

$source = Get-Content "$PSScriptRoot\Roda.nsi" -Raw
$functions = foreach ($name in 'un.RemoveFolder', 'un.DropSpokeRecords') {
    $match = [regex]::Match($source, "(?ms)^Function $([regex]::Escape($name))\r?$.*?^FunctionEnd")
    Assert $match.Success "$name is in Roda.nsi"
    $match.Value.Replace('Software\Spokes', "$key\Spokes")
}

$held = @()
try {
    New-Item -ItemType Directory "$roda\System" -Force | Out-Null
    Set-Content "$root\setup.nsi" @"
Unicode True
OutFile "$root\test-uninstall.exe"
RequestExecutionLevel user
!include "LogicLib.nsh"
Var UnRoot
Section
  WriteUninstaller "$roda\System\un.exe"
SectionEnd
Section "Uninstall"
  StrCpy `$UnRoot "$roda"
  Push "$roda\Android"
  Call un.RemoveFolder
  Push "$roda\Machines"
  Call un.RemoveFolder
  Push "$roda\Spokes"
  Call un.RemoveFolder
  Call un.DropSpokeRecords
SectionEnd
$($functions -join "`r`n")
"@
    & $makensis /V2 "$root\setup.nsi"
    Assert ($LASTEXITCODE -eq 0) 'the test uninstaller compiles'
    Start-Process "$root\test-uninstall.exe" '/S' -Wait

    # a junction inside a ticked folder, and a ticked folder that is one itself
    New-TestFile "$outside\linked\keep.txt"
    New-TestFile "$outside\machines\keep.txt"
    New-TestFile "$roda\Android\deep\own.txt"
    New-Item -ItemType Junction "$roda\Android\deep\link" -Target "$outside\linked" | Out-Null
    New-Item -ItemType Junction "$roda\Machines" -Target "$outside\machines" | Out-Null
    # a path over Windows' old limit of 260 characters
    $deep = "$roda\Android\long\" + ('d' * 120) + '\' + ('e' * 120)
    [IO.Directory]::CreateDirectory("\\?\$deep") | Out-Null
    [IO.File]::WriteAllText("\\?\$deep\long.txt", '')
    # a file in use, in a plain folder and in a Spoke
    New-TestFile "$roda\Android\open.txt"
    New-TestFile "$roda\Spokes\InUse\open.txt"
    New-TestFile "$roda\Spokes\Gone\gone.exe"
    New-TestFile "$outside\Spoke-Elsewhere\elsewhere.exe"
    Set-Record Gone "$roda\Spokes\Gone"
    Set-Record InUse "$roda\Spokes\InUse"
    Set-Record Elsewhere "$outside\Spoke-Elsewhere"
    $held = "$roda\Android\open.txt", "$roda\Spokes\InUse\open.txt" | ForEach-Object { [IO.File]::Open($_, 'Open', 'Read', 'Read') }

    Start-Process "$roda\System\un.exe" "/S _?=$roda\System" -Wait

    Assert (Test-Path "$outside\linked\keep.txt") 'a junction inside a ticked folder keeps its target''s files'
    Assert (Test-Path "$outside\machines\keep.txt") 'a ticked folder that is a junction keeps its target''s files'
    Assert (-not (Test-Path "$roda\Machines")) 'that junction is gone'
    Assert (-not [IO.Directory]::Exists("\\?\$roda\Android\long")) 'a path over 260 characters goes too'
    Assert (((Get-ChildItem "$roda\Android" -Recurse -Force).Name -join ',') -eq 'open.txt') 'all but the file in use is gone'
    Assert (-not (Test-Path "HKCU:\$key\Spokes\Gone")) 'a removed Spoke''s record is gone'
    Assert (Test-Path "HKCU:\$key\Spokes\InUse") 'a Spoke whose folder stayed keeps its record'
    Assert (Test-Path "HKCU:\$key\Spokes\Elsewhere") 'a Spoke installed elsewhere keeps its record'

    'OK: removing ticked folders'
}
finally {
    $held | ForEach-Object { $_.Dispose() }
    Remove-Item "HKCU:\$key" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
