// Roda addition (new file, 26 Dec 2026, card 1859A, second half). Licensed under the Apache License 2.0, like the rest of this tree.
// The uninstaller makes Explorer the shell again for the account that removes Roda. Another account on the PC that chose
// Roda has its own Winlogon "Shell" value, in its own registry hive, which only administrators can open. This puts those
// values back with one administrator step, and changes a value only when it names the Roda that is being removed.
//
// The step is Windows' own powershell.exe with a fixed script (as in ProtectedFolder): it is given the path of the Roda that
// goes (only compared, never run) and a pipe name, reads the account list from HKLM itself (so its size does not grow with
// the number of accounts), and answers over the pipe. No program from a folder the user can write to is run with
// administrator rights.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Roda.Common
{
    public static class OtherUsersShell
    {
        /// <summary>An account with a profile on this PC. Profile: its folder, which holds its registry file NTUSER.DAT.</summary>
        public readonly record struct Account(string Sid, string Name, string Profile);

        /// <summary>Done: every account whose shell named this Roda has Explorer again. NotAllDone: Failed are the accounts
        /// that could not be answered for. NotRun: nothing was tried (rights refused, or not asked); Failed is every account.
        /// Restart: accounts whose registry file Windows kept open after the step; the PC must restart before they sign in.</summary>
        public enum Status { Done, NotAllDone, NotRun }

        public readonly record struct Outcome(Status Status, IReadOnlyList<string> Failed, IReadOnlyList<string> Restart);

        private const string ProfileListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";
        private const string AccountSidPattern = @"^S-1-(5-21|12-1)(-\d+)+$";
        internal const string SidPatternLine = "$sidPattern = '" + AccountSidPattern + "'\n";
        private static readonly Regex AccountSid = new(AccountSidPattern);

        /// <summary>The accounts with a profile besides <paramref name="ownSid"/>, from the machine's profile list (readable
        /// without administrator rights; whether such an account's shell is Roda is not).</summary>
        public static List<Account> OtherAccounts(RegistryKey machine, string ownSid)
        {
            var found = new List<Account>();
            using RegistryKey list = machine.OpenSubKey(ProfileListKey);
            foreach (string sid in list?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (!AccountSid.IsMatch(sid) || string.Equals(sid, ownSid, StringComparison.OrdinalIgnoreCase)) continue;
                using RegistryKey one = list.OpenSubKey(sid);
                string path = one?.GetValue("ProfileImagePath") as string;
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
                found.Add(new Account(sid, Path.GetFileName(Path.TrimEndingDirectorySeparator(path)), path));
            }
            return found;
        }

        public static bool IsAdministrator()
        {
            using WindowsIdentity me = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>Puts Explorer back for every account whose Shell names <paramref name="roda"/>. Runs the administrator step,
        /// which Windows asks about when <paramref name="mayAsk"/> and this process is not elevated yet; without
        /// <paramref name="mayAsk"/> a process that is not elevated tries nothing.</summary>
        public static Outcome Run(string roda, string ownSid, IReadOnlyList<Account> accounts, bool mayAsk, Func<string, string, IEnumerable<string>> step = null)
        {
            var none = Array.Empty<string>();
            if (accounts.Count == 0) return new Outcome(Status.Done, none, none);
            if (!mayAsk && !IsAdministrator()) return new Outcome(Status.NotRun, accounts.Select(a => a.Name).ToList(), none);
            string pipe = "roda-shells-" + Guid.NewGuid().ToString("N");
            var answers = (step ?? ElevatedStep)(Script(roda, ownSid, pipe), pipe);
            if (answers == null) return new Outcome(Status.NotRun, accounts.Select(a => a.Name).ToList(), none);

            var answered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var failed = new List<string>();
            var restart = new List<string>();
            foreach (string line in answers)
            {
                string[] part = line.Split('\t');
                if (part.Length < 2 || !accounts.Any(a => string.Equals(a.Sid, part[1], StringComparison.OrdinalIgnoreCase))) continue;
                string name = accounts.First(a => string.Equals(a.Sid, part[1], StringComparison.OrdinalIgnoreCase)).Name;
                answered.Add(part[1]);
                if (part[0] == "failed") failed.Add(name);
                else if (part[0] == "stuck" || part[0] == "failedstuck") restart.Add(name);
            }
            failed.AddRange(accounts.Where(a => !answered.Contains(a.Sid)).Select(a => a.Name));
            return new Outcome(failed.Count == 0 ? Status.Done : Status.NotAllDone, failed, restart);
        }

        /// <summary>The script that runs with administrator rights. Only the path of the Roda that goes (compared, never run)
        /// and a pipe name go in.</summary>
        internal static string Script(string roda, string ownSid, string pipe)
        {
            if (!Regex.IsMatch(pipe, "^roda-shells-[0-9a-f]{32}$")) throw new ArgumentException("not a pipe name: " + pipe);
            if (!AccountSid.IsMatch(ownSid)) throw new ArgumentException("not an account: " + ownSid);
            if (!Path.IsPathRooted(roda) || roda.Any(char.IsControl)) throw new ArgumentException("not a path: " + roda);
            return AdministratorScript.OnlyWindowsCommands + "\n$ErrorActionPreference = 'Stop'\n"
                + $"$roda = {AdministratorScript.PsLiteral(roda)}\n$pipe = '{pipe}'\n$own = '{ownSid}'\n{SidPatternLine}$profileList = '{ProfileListKey}'\n"
                + Functions + Main;
        }

        // Reset-Shell is all that touches a registry value: the user's Winlogon key, the one value Shell, and only when it
        // names the Roda that goes. Reset-Account opens the hive and always closes it again, unless it was open already.
        // 'stuck': Windows kept the hive open after ten tries; the account cannot sign in until the PC restarts.
        internal const string Functions = """
$winlogon = 'Software\Microsoft\Windows NT\CurrentVersion\Winlogon'
$reg = [System.IO.Path]::Combine([Environment]::SystemDirectory, 'reg.exe')

function Reset-Shell($user, [string]$roda) {
    $key = $user.OpenSubKey($winlogon, $true)
    if ($null -eq $key) { return 'none' }
    try {
        $value = $key.GetValue('Shell')
        if ($value -isnot [string] -or $value.Trim().Trim('"') -ine $roda) { return 'none' }
        $key.DeleteValue('Shell')
        return 'reset'
    } finally { $key.Dispose() }
}

function Reset-Account([string]$sid, [string]$profile, [string]$roda) {
    $open = [Microsoft.Win32.Registry]::Users.OpenSubKey($sid)
    if ($null -ne $open) {
        try { return Reset-Shell $open $roda } finally { $open.Dispose() }
    }
    $file = [System.IO.Path]::Combine($profile, 'NTUSER.DAT')
    if (-not [System.IO.File]::Exists($file)) { throw 'its registry file is not there' }
    $mount = 'RodaShell-' + [Guid]::NewGuid().ToString('N')
    & $reg load ('HKU\' + $mount) $file | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'its registry could not be opened' }
    $result = 'none'
    $failure = $null
    try {
        $hive = [Microsoft.Win32.Registry]::Users.OpenSubKey($mount)
        try { $result = Reset-Shell $hive $roda } finally { $hive.Dispose() }
    } catch { $failure = $_ }
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    $closed = $false
    for ($i = 0; $i -lt 10 -and -not $closed; $i++) {
        & $reg unload ('HKU\' + $mount) | Out-Null
        $closed = ($LASTEXITCODE -eq 0)
        if (-not $closed) { Start-Sleep -Milliseconds 300 }
    }
    if (-not $closed) { if ($null -ne $failure) { return 'failedstuck' } else { return 'stuck' } }
    if ($null -ne $failure) { throw $failure }
    return $result
}

# The accounts to look at: a profile list's accounts with a profile folder, except $own (the account that uninstalls,
# which the uninstaller has seen to itself; given by the caller, never read here: this may run as another administrator).
function Get-Accounts($list, [string]$own) {
    foreach ($sid in $list.GetSubKeyNames()) {
        if ($sid -notmatch $sidPattern -or $sid -ieq $own) { continue }
        $one = $list.OpenSubKey($sid)
        $path = $one.GetValue('ProfileImagePath')
        $one.Dispose()
        if (-not $path -or -not [System.IO.Directory]::Exists($path)) { continue }
        [pscustomobject]@{ Sid = $sid; Path = $path }
    }
}
""";

        private const string Main = """

$client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $pipe, [System.IO.Pipes.PipeDirection]::Out)
$client.Connect(10000)
$writer = New-Object System.IO.StreamWriter($client, (New-Object System.Text.UTF8Encoding($false)))
$list = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($profileList)
foreach ($a in @(Get-Accounts $list $own)) {
    try {
        $answer = Reset-Account $a.Sid $a.Path $roda
        $writer.WriteLine($answer + "`t" + $a.Sid)
        if ($answer -eq 'failedstuck') { $writer.WriteLine("failed`t" + $a.Sid) }
    }
    catch { $writer.WriteLine("failed`t" + $a.Sid + "`t" + $_.Exception.Message) }
    $writer.Flush()
}
$writer.Dispose()
""";

        /// <summary>Starts the script with Windows' administrator question (none when this process is elevated already) and
        /// reads its answers: "reset", "none", "stuck" or "failed", a tab, the account's SID. Null: the question was answered
        /// No or the step could not start.</summary>
        private static IEnumerable<string> ElevatedStep(string script, string pipe)
        {
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            using var server = new NamedPipeServerStream(pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            var start = new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded)
            {
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            if (!IsAdministrator()) start.Verb = "runas";
            Process p;
            try { p = Process.Start(start); }
            catch (Win32Exception) { return null; }   // 1223: No at the administrator question
            using (p)
            {
                var connected = server.WaitForConnectionAsync();
                while (!connected.IsCompleted && !p.HasExited) Task.Delay(100).Wait();
                if (!connected.IsCompleted && !connected.Wait(1000)) return new List<string>();
                var lines = new List<string>();
                using var reader = new StreamReader(server, new UTF8Encoding(false));
                string line;
                while ((line = reader.ReadLine()) != null) lines.Add(line);
                p.WaitForExit(30000);
                return lines;
            }
        }
    }
}
