# Builds Roda's helper on the phone (roda-phone-icons.jar) from src\. Needs a Java kit (JDK 17 or newer) and Android's
# D8 compiler (r8.jar, from Google's Maven repository: com.android.tools:r8). Neither is kept in the repository; the
# built jar is, so Roda itself builds without them.
#
#   .\build.ps1 -Jdk <folder of the JDK> -R8 <path of r8.jar>
#
# stubs\ holds stand-ins for the few Android classes the helper uses. They are only compiled against, never shipped:
# on the phone Android's own classes are used.
param([Parameter(Mandatory)][string]$Jdk, [Parameter(Mandatory)][string]$R8)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("roda-phone-helper-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$work\stubs", "$work\classes" | Out-Null
try {
    $javac = Join-Path $Jdk 'bin\javac.exe'
    $java = Join-Path $Jdk 'bin\java.exe'
    $stubs = Get-ChildItem -Recurse -Filter *.java "$here\stubs" | ForEach-Object FullName
    $sources = Get-ChildItem -Recurse -Filter *.java "$here\src" | ForEach-Object FullName
    & $javac -nowarn --release 8 '-Xlint:-options' -d "$work\stubs" $stubs
    if ($LASTEXITCODE -ne 0) { throw "the stand-ins did not compile" }
    & $javac -nowarn --release 8 '-Xlint:-options' -cp "$work\stubs" -d "$work\classes" $sources
    if ($LASTEXITCODE -ne 0) { throw "the helper did not compile" }
    $classes = Get-ChildItem -Recurse -Filter *.class "$work\classes" | ForEach-Object FullName
    $jar = Join-Path $here 'roda-phone-icons.jar'
    if (Test-Path $jar) { Remove-Item -Force $jar }
    & $java -cp $R8 com.android.tools.r8.D8 --release --min-api 26 --classpath "$work\stubs" --output $jar $classes
    if ($LASTEXITCODE -ne 0) { throw "D8 did not make the jar" }
    Get-Item $jar | Select-Object Name, Length
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
