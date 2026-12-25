# Installs over a running program with InUse.nsh, in a throwaway folder under TEMP. It compiles a setup of its own:
# Roda's real setup closes the running Roda, so it is never run for this.
$ErrorActionPreference = 'Stop'

$makensis = (Get-Command makensis -ErrorAction SilentlyContinue).Source
if (-not $makensis) { $makensis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
$root = Join-Path ([IO.Path]::GetTempPath()) "roda-inuse-test-$PID"
$new = Join-Path $root 'new'
$target = Join-Path $root 'target'

function Assert($condition, $what) { if (-not $condition) { throw "FAILED: $what" } }
function Hash($path) { (Get-FileHash $path).Hash }

# the old install: a program that will be running, a library that will be loaded, and a library nobody holds
function Reset-Folders {
    Remove-Item $new, $target -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory $new, $target | Out-Null
    Copy-Item "$env:SystemRoot\System32\cmd.exe" "$target\helper.exe"
    Copy-Item "$env:SystemRoot\System32\version.dll" "$target\loaded.dll"
    Copy-Item "$env:SystemRoot\System32\version.dll" "$target\free.dll"
    New-Item -ItemType Directory "$target\sub\deeper", "$new\sub\deeper" | Out-Null
    Copy-Item "$env:SystemRoot\System32\version.dll" "$target\sub\deeper\loaded-deep.dll"
    foreach ($name in 'helper.exe', 'loaded.dll', 'free.dll', 'sub\deeper\loaded-deep.dll') {
        Copy-Item "$target\$name" "$new\$name"
        Add-Content "$new\$name" 'newer'   # extra bytes after the image: another file that still runs
    }
}

function Install {
    $p = Start-Process "$root\test-inuse.exe" "/S /D=$target" -PassThru -Wait
    $p.ExitCode
}

Add-Type -Namespace Roda -Name Native -MemberDefinition @'
[DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibraryW(string path);
[DllImport("kernel32.dll")] public static extern bool FreeLibrary(IntPtr module);
'@

$helper = $null
$module = [IntPtr]::Zero
$deepModule = [IntPtr]::Zero
try {
    New-Item -ItemType Directory $root | Out-Null
    Set-Content "$root\setup.nsi" @"
Unicode True
OutFile "$root\test-inuse.exe"
RequestExecutionLevel user
!include "$PSScriptRoot\InUse.nsh"
Section
  SetOutPath "`$INSTDIR"
  Call MoveInUseAside
  File /r "$new\*.*"
SectionEnd
"@
    Reset-Folders
    & $makensis /V2 "$root\setup.nsi"
    Assert ($LASTEXITCODE -eq 0) 'the test setup compiles'

    # 1. over a running program and a loaded library: every file is replaced, and the program runs on
    $helper = Start-Process "$target\helper.exe" '/k' -PassThru -WindowStyle Hidden
    $module = [Roda.Native]::LoadLibraryW("$target\loaded.dll")
    Assert ($module -ne [IntPtr]::Zero) 'the library loads'
    $deepModule = [Roda.Native]::LoadLibraryW("$target\sub\deeper\loaded-deep.dll")
    Assert ($deepModule -ne [IntPtr]::Zero) 'the library in a sub-folder loads'
    Assert ((Install) -eq 0) 'the setup succeeds'
    foreach ($name in 'helper.exe', 'loaded.dll', 'free.dll', 'sub\deeper\loaded-deep.dll') {
        Assert ((Hash "$target\$name") -eq (Hash "$new\$name")) "$name is the new one"
    }
    Assert (-not $helper.HasExited) 'the program is still running'

    # the next setup clears what was moved aside, once it is free
    $helper.Kill(); $helper.WaitForExit()
    [Roda.Native]::FreeLibrary($module) | Out-Null; $module = [IntPtr]::Zero
    [Roda.Native]::FreeLibrary($deepModule) | Out-Null; $deepModule = [IntPtr]::Zero
    Assert ((Install) -eq 0) 'the second setup succeeds'
    Assert (-not (Test-Path "$target\in-use")) 'the moved-aside files are gone'

    # 2. a file that can be neither written nor renamed: the setup fails and every file stays as it was
    Reset-Folders
    $before = Get-ChildItem $target -File -Recurse | ForEach-Object { Hash $_.FullName }
    $held = [IO.File]::Open("$target\loaded.dll", 'Open', 'Read', 'Read')
    try { Assert ((Install) -ne 0) 'the setup fails' } finally { $held.Dispose() }
    $after = Get-ChildItem $target -File -Recurse | ForEach-Object { Hash $_.FullName }
    Assert (-not (Compare-Object $before $after)) 'nothing was changed'

    'OK: installing over running programs'
}
finally {
    if ($helper -and -not $helper.HasExited) { $helper.Kill(); $helper.WaitForExit() }
    if ($module -ne [IntPtr]::Zero) { [Roda.Native]::FreeLibrary($module) | Out-Null }
    if ($deepModule -ne [IntPtr]::Zero) { [Roda.Native]::FreeLibrary($deepModule) | Out-Null }
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
