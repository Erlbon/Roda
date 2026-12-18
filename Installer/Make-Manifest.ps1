# Make-Manifest.ps1 - the signed file Roda reads instead of asking GitHub's API once per part (Roda addition, 18 Dec 2026).
#
# Asks GitHub (with your gh login, so 5000 asks an hour) for the latest release of Roda and of every repository in the
# parts list, writes them to parts.json and signs it into parts.json.sig. Roda checks the signature against the public key
# built into ReleaseManifest.cs; a file that is not signed with the private key is not used.
#
#   First time:   powershell -NoProfile -File Installer\Make-Manifest.ps1 -NewKey -KeyFile <private key file>
#                 prints the public X and Y: put them in ReleaseManifest.cs. Keep the key file off the repository.
#   Each release: powershell -NoProfile -File Installer\Make-Manifest.ps1 -KeyFile <key file> [-Out <folder>] [-Upload]
#                 -Upload puts both files on Roda's "manifest" prerelease (made when missing), replacing the old ones.
#                 Run it after any release of Roda or of a part, or the PCs see the old version.
param(
    [string]$KeyFile = $env:RODA_MANIFEST_KEY,
    [string]$Out = (Join-Path $PSScriptRoot '..\out'),
    [switch]$NewKey,
    [switch]$Upload
)
$ErrorActionPreference = 'Stop'
if (-not $KeyFile) { throw 'Give -KeyFile (or set RODA_MANIFEST_KEY).' }

if ($NewKey) {
    if (Test-Path $KeyFile) { throw "$KeyFile exists; not overwritten." }
    $params = New-Object System.Security.Cryptography.CngKeyCreationParameters
    $params.ExportPolicy = [System.Security.Cryptography.CngExportPolicies]::AllowPlaintextExport
    $key = [System.Security.Cryptography.CngKey]::Create([System.Security.Cryptography.CngAlgorithm]::ECDsaP256, $null, $params)
    [IO.File]::WriteAllText($KeyFile, [Convert]::ToBase64String($key.Export([System.Security.Cryptography.CngKeyBlobFormat]::EccPrivateBlob)))
    $pub = $key.Export([System.Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob)   # 8 bytes of header, then X and Y
    'PublicX = ' + (($pub[8..39] | ForEach-Object { $_.ToString('x2') }) -join '')
    'PublicY = ' + (($pub[40..71] | ForEach-Object { $_.ToString('x2') }) -join '')
    return
}

$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = Resolve-Path $Out

$parts = (Get-Content (Join-Path $repo 'src\Roda.Common\Spokes\spokes.json') -Raw | ConvertFrom-Json).parts
$repositories = @('Erlbon/Roda') + @($parts | Where-Object { $_.repository } | ForEach-Object { $_.repository }) | Sort-Object -Unique

$releases = [ordered]@{}
foreach ($name in $repositories) {
    $ErrorActionPreference = 'Continue'   # PowerShell 5.1 turns gh's stderr text into an error under 'Stop'
    $answer = & gh api "repos/$name/releases/latest" 2>&1
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0) {
        if (($answer -join ' ') -match 'Not Found') { $releases[$name] = $null; continue }   # no release, or private
        throw "GitHub did not answer for $name : $answer"                                    # never publish half a list
    }
    $r = ($answer -join "`n") | ConvertFrom-Json
    $releases[$name] = [ordered]@{
        tag_name     = $r.tag_name
        draft        = $r.draft
        prerelease   = $r.prerelease
        published_at = $r.published_at
        html_url     = $r.html_url
        assets       = @($r.assets | ForEach-Object { [ordered]@{ name = $_.name; size = $_.size; browser_download_url = $_.browser_download_url; digest = $_.digest } })
    }
}

$manifest = [ordered]@{ format = 1; generated = (Get-Date).ToUniversalTime().ToString('o'); releases = $releases }
$file = Join-Path $Out 'parts.json'
[IO.File]::WriteAllText($file, ($manifest | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))

$cng = [System.Security.Cryptography.CngKey]::Import([Convert]::FromBase64String([IO.File]::ReadAllText($KeyFile).Trim()), [System.Security.Cryptography.CngKeyBlobFormat]::EccPrivateBlob)
$ecdsa = New-Object System.Security.Cryptography.ECDsaCng($cng)
$signature = $ecdsa.SignData([IO.File]::ReadAllBytes($file), [System.Security.Cryptography.HashAlgorithmName]::SHA256)
[IO.File]::WriteAllText("$file.sig", [Convert]::ToBase64String($signature))
"Wrote $file and $file.sig ($($repositories.Count) repositories)"

if ($Upload) {
    & gh release view manifest --repo Erlbon/Roda *> $null
    if ($LASTEXITCODE -ne 0) {
        & gh release create manifest --repo Erlbon/Roda --prerelease --title 'Manifest' --notes 'The signed list of latest releases that Roda reads. Replaced at each release; not a Roda version.'
        if ($LASTEXITCODE -ne 0) { throw 'Could not create the manifest release.' }
    }
    & gh release upload manifest $file "$file.sig" --repo Erlbon/Roda --clobber
    if ($LASTEXITCODE -ne 0) { throw 'Could not upload the manifest.' }
    'Uploaded to https://github.com/Erlbon/Roda/releases/tag/manifest'
}
