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

    # un.MayRemovePart: what "Yes" may delete from a parts-outside.txt that anything running as the user can write.
    # The Programs\Spoke- prefix is pointed into the throwaway folder; nothing is deleted, the function only answers.
    $mayFunction = [regex]::Match($source, "(?ms)^Function un\.MayRemovePart\r?$.*?^FunctionEnd")
    Assert $mayFunction.Success 'un.MayRemovePart is in Roda.nsi'
    $contains = [regex]::Match($source, '(?ms)^!macro StrContainsFunction un\r?$.*?^!macroend')
    Assert $contains.Success 'the StrContains macro is in Roda.nsi'
    $programs = "$root\Programs"
    New-Item -ItemType Directory "$programs\Spoke-Good\sub", "$programs\Other", "$root\outside" -Force | Out-Null
    $cases = @(
        @("$programs\Spoke-Good", '1', 'a Spoke folder directly in Programs may go'),
        @("$programs\Spoke-Good\sub", '0', 'a folder nested in it does not'),
        @("$programs\Spoke-Good/sub", '0', 'a forward slash does not get past the nesting check'),
        @("$programs\Spoke-Good\..\..\outside", '0', 'a path with .. does not'),
        @("$programs\Other", '0', 'a folder in Programs without the Spoke- prefix does not'),
        @("$root\outside", '0', 'a folder outside Programs does not'),
        @("$programs\Spoke-Missing", '0', 'a folder that is not there does not'))
    New-Item -ItemType Directory "$root\mr" -Force | Out-Null
    $calls = ($cases | ForEach-Object { "  StrCpy `$R3 `"$($_[0])`"`r`n  Call un.MayRemovePart`r`n  FileWrite `$9 `"`$R4`$\r`$\n`"" }) -join "`r`n"
    Set-Content "$root\mr\setup.nsi" @"
Unicode True
OutFile "$root\mr\test-may.exe"
RequestExecutionLevel user
Section
  WriteUninstaller "$root\mr\un.exe"
SectionEnd
Section "Uninstall"
  FileOpen `$9 "$root\mr\answers.txt" w
$calls
  FileClose `$9
SectionEnd
$($contains.Value)
!insertmacro StrContainsFunction "un."
$($mayFunction.Value.Replace('$LOCALAPPDATA\Programs\Spoke-', "$programs\Spoke-"))
"@
    & $makensis /V2 "$root\mr\setup.nsi"
    Assert ($LASTEXITCODE -eq 0) 'the MayRemovePart test uninstaller compiles'
    Start-Process "$root\mr\test-may.exe" '/S' -Wait
    Start-Process "$root\mr\un.exe" "/S _?=$root\mr" -Wait
    $answers = @(Get-Content "$root\mr\answers.txt")
    Assert ($answers.Count -eq $cases.Count) 'every case got an answer'
    for ($i = 0; $i -lt $cases.Count; $i++) { Assert ($answers[$i] -eq $cases[$i][1]) $cases[$i][2] }

    'OK: which listed folders Yes may remove'

    # un.ProtectedCopies, in a throwaway folder and with task names that do not exist, so without administrator rights
    $copies = foreach ($name in 'un.ProtectedCopies', 'un.ProtectedLeft') {
        $match = [regex]::Match($source, "(?ms)^Function $([regex]::Escape($name))\r?$.*?^FunctionEnd")
        Assert $match.Success "$name is in Roda.nsi"
        $match.Value.Replace('$PROGRAMFILES64', "$root\Program Files").Replace('"runas"', '"open"').Replace('Roda search', "Roda search test $PID").Replace('Spoke-Sincere sensors', "Sincere test $PID")
    }
    New-Item -ItemType Directory "$root\pc" -Force | Out-Null
    Set-Content "$root\pc\setup.nsi" @"
Unicode True
OutFile "$root\pc\test-copies.exe"
RequestExecutionLevel user
!include "LogicLib.nsh"
Var UnAdminLeft
Section
  WriteUninstaller "$root\pc\un.exe"
SectionEnd
Section "Uninstall"
  Call un.ProtectedCopies
  FileOpen `$9 "$root\pc\left.txt" w
  FileWrite `$9 "`$UnAdminLeft"
  FileClose `$9
SectionEnd
$($copies -join "`r`n")
"@
    & $makensis /V2 "$root\pc\setup.nsi"
    Assert ($LASTEXITCODE -eq 0) 'the protected copies test uninstaller compiles'
    Start-Process "$root\pc\test-copies.exe" '/S' -Wait
    $protected = "$root\Program Files\Roda"
    'SearchHost', 'Sincere', 'PEroxide', 'Roda' | ForEach-Object { New-TestFile "$protected\$_\deep\helper.dll" }
    New-TestFile "$protected\install-error.txt"
    New-TestFile "$protected\StartupTurnedOff\turned-off.lnk"
    Start-Process "$root\pc\un.exe" "/S _?=$root\pc" -Wait
    Assert (((Get-ChildItem $protected -Recurse -Force -File).Name -join ',') -eq 'turned-off.lnk') 'every protected copy goes, and what was turned off for every account stays'
    Assert (-not (Get-Content "$root\pc\left.txt")) 'nothing is reported as left'
    Remove-Item "$protected\StartupTurnedOff" -Recurse
    New-TestFile "$protected\SearchHost\open.dll"
    $held = @($held) + [IO.File]::Open("$protected\SearchHost\open.dll", 'Open', 'Read', 'Read')
    Start-Process "$root\pc\un.exe" "/S _?=$root\pc" -Wait
    Assert ((Get-Content "$root\pc\left.txt" -Raw) -match 'helpers stay') 'a copy that could not go is told'
    $held[-1].Dispose()
    Start-Process "$root\pc\un.exe" "/S _?=$root\pc" -Wait
    Assert (-not (Test-Path $protected)) 'the empty folder goes too'

    'OK: Roda''s protected copies'
}
finally {
    $held | ForEach-Object { $_.Dispose() }
    Remove-Item "HKCU:\$key" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
