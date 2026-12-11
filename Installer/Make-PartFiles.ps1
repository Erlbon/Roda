# Make-PartFiles.ps1 - the files the Spoke Manager reads from every Roda release (Roda addition, 10 Dec 2026, 2623B 2672C).
#
# Makes, in the output folder:
#   spokes.json          the list of parts (a copy of src\Roda.Common\Spokes\spokes.json), read by Roda's Spokes page
#   Roda-wallpapers.zip  Roda's wheel pictures and their list (src\Roda\Wallpapers), the "Roda's wallpapers" part
# and prints their SHA256SUMS lines. Put both files up with the release, beside the setup and the zip, and list them
# in the release's SHA256SUMS.txt with the others: Roda uses no file that is not listed there.
#
# Run from the repository:  powershell -NoProfile -File Installer\Make-PartFiles.ps1 [-Out <folder>]
param(
    [string]$Out = (Join-Path $PSScriptRoot '..\out')
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = Resolve-Path $Out

$list = Join-Path $repo 'src\Roda.Common\Spokes\spokes.json'
$null = Get-Content $list -Raw | ConvertFrom-Json   # stops here when the list is not valid JSON
Copy-Item $list (Join-Path $Out 'spokes.json') -Force

$pictures = Join-Path $repo 'src\Roda\Wallpapers'
$zip = Join-Path $Out 'Roda-wallpapers.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($file in Get-ChildItem $pictures -File | Where-Object { $_.Extension -eq '.jpg' -or $_.Name -eq 'wallpapers.json' }) {
        $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $file.Name, 'Optimal')
    }
}
finally {
    $archive.Dispose()
}

foreach ($name in 'spokes.json', 'Roda-wallpapers.zip') {
    $hash = (Get-FileHash (Join-Path $Out $name) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name"
}
