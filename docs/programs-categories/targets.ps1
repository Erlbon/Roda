$sh = New-Object -ComObject WScript.Shell
Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu","$env:ProgramData\Microsoft\Windows\Start Menu" -Recurse -Include *.lnk | ForEach-Object {
  $t = try { $sh.CreateShortcut($_.FullName).TargetPath } catch { "" }
  "$($_.BaseName)`t$t`t$($_.FullName)"
} | Out-File -Encoding utf8 C:\Temp\Claude\roda-programs\targets.tsv
Get-StartApps | ForEach-Object { "$($_.Name)`t$($_.AppID)" } | Out-File -Encoding utf8 C:\Temp\Claude\roda-programs\startapps.tsv
