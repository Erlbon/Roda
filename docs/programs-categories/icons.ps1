Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class S { [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint a; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string n; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=80)] public string t; }
[DllImport("shell32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string p, uint at, ref SHFILEINFO f, uint cb, uint fl);
[DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h); }
"@
$files = Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu","$env:ProgramData\Microsoft\Windows\Start Menu" -Recurse -Include *.lnk,*.url,*.exe
$sw=[Diagnostics.Stopwatch]::StartNew(); $slow=@()
foreach($f in $files){ $t=[Diagnostics.Stopwatch]::StartNew(); $i=New-Object S+SHFILEINFO; [S]::SHGetFileInfo($f.FullName,0,[ref]$i,[Runtime.InteropServices.Marshal]::SizeOf($i),0x101) | Out-Null; if($i.hIcon -ne 0){[S]::DestroyIcon($i.hIcon)|Out-Null}; $slow += [pscustomobject]@{ms=$t.ElapsedMilliseconds; f=$f.Name} }
"files: $($files.Count) total ms: $($sw.ElapsedMilliseconds)"
$slow | Sort-Object ms -Descending | Select-Object -First 8 | Format-Table -AutoSize
