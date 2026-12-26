// Roda addition (new file, 26 Dec 2026, card 1859A, second half). Licensed under the Apache License 2.0, like the rest of this tree.
// The uninstaller makes Explorer the shell again for the account that removes Roda. Another account on the PC that chose
// Roda has its own Winlogon "Shell" value, in its own registry hive, which only administrators can open. This puts those
// values back with one administrator step, and changes a value only when it names the Roda that is being removed.
//
// The step is Windows' own powershell.exe with a fixed script (as in ProtectedFolder): it is given the path of the Roda that
// goes (only compared, never run) and a list of accounts read from HKLM, and answers over a pipe. No program from a folder the
// user can write to is run with administrator rights.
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
        /// that could not be answered for. NotRun: nothing was tried (rights refused, or not asked); Failed is every account.</summary>
        public enum Status { Done, NotAllDone, NotRun }

        public readonly record struct Outcome(Status Status, IReadOnlyList<string> Failed, IReadOnlyList<string> Reset);

        private const string ProfileListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";
        private static readonly Regex AccountSid = new(@"^S-1-(5-21|12-1)(-\d+)+$");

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
        public static Outcome Run(string roda, IReadOnlyList<Account> accounts, bool mayAsk, Func<string, string, IEnumerable<string>> step = null)
        {
            var names = accounts.Select(a => a.Name).ToList();
            if (accounts.Count == 0) return new Outcome(Status.Done, Array.Empty<string>(), Array.Empty<string>());
            if (!mayAsk && !IsAdministrator()) return new Outcome(Status.NotRun, names, Array.Empty<string>());
            string pipe = "roda-shells-" + Guid.NewGuid().ToString("N");
            var answers = (step ?? ElevatedStep)(Script(roda, accounts, pipe), pipe);
            if (answers == null) return new Outcome(Status.NotRun, names, Array.Empty<string>());

            var reset = new List<string>();
            var answered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var failed = new List<string>();
            foreach (string line in answers)
            {
                string[] part = line.Split('\t');
                if (part.Length < 2) continue;
                answered.Add(part[1]);
                if (part[0] == "reset") reset.Add(part[1]);
                else if (part[0] == "failed") failed.Add(part[1]);
            }
            failed.AddRange(names.Where(n => !answered.Contains(n)));
            return new Outcome(failed.Count == 0 ? Status.Done : Status.NotAllDone, failed, reset);
        }

        /// <summary>The script that runs with administrator rights. Only the path of the Roda that goes (compared, never run),
        /// accounts from HKLM and a pipe name go in.</summary>
        internal static string Script(string roda, IReadOnlyList<Account> accounts, string pipe)
        {
            if (!Regex.IsMatch(pipe, "^roda-shells-[0-9a-f]{32}$")) throw new ArgumentException("not a pipe name: " + pipe);
            if (!Path.IsPathRooted(roda) || roda.Any(char.IsControl)) throw new ArgumentException("not a path: " + roda);
            foreach (Account a in accounts)
            {
                if (!AccountSid.IsMatch(a.Sid) || a.Profile.Any(char.IsControl) || a.Name.Any(char.IsControl)) throw new ArgumentException("not an account: " + a.Sid);
            }
            var list = string.Join(", ", accounts.Select(a => $"@{{Sid = {Quote(a.Sid)}; Name = {Quote(a.Name)}; Profile = {Quote(a.Profile)}}}"));
            return AdministratorScript.OnlyWindowsCommands + "\n$ErrorActionPreference = 'Stop'\n"
                + $"$roda = {Quote(roda)}\n$pipe = '{pipe}'\n$accounts = @({list})\n"
                + Functions + Main;
        }

        private static string Quote(string text) => "'" + text.Replace("'", "''") + "'";

        // Reset-Shell is all that touches a registry value: the user's Winlogon key, the one value Shell, and only when it
        // names the Roda that goes. Reset-Account opens the hive and always closes it again, unless it was open already.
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
    try {
        $hive = [Microsoft.Win32.Registry]::Users.OpenSubKey($mount)
        try { return Reset-Shell $hive $roda } finally { $hive.Dispose() }
    } finally {
        [GC]::Collect(); [GC]::WaitForPendingFinalizers()
        for ($i = 0; $i -lt 10; $i++) {
            & $reg unload ('HKU\' + $mount) | Out-Null
            if ($LASTEXITCODE -eq 0) { break }
            Start-Sleep -Milliseconds 300
        }
    }
}
""";

        private const string Main = """

$client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $pipe, [System.IO.Pipes.PipeDirection]::Out)
$client.Connect(10000)
$writer = New-Object System.IO.StreamWriter($client, (New-Object System.Text.UTF8Encoding($false)))
foreach ($a in $accounts) {
    try { $writer.WriteLine((Reset-Account $a.Sid $a.Profile $roda) + "`t" + $a.Name) }
    catch { $writer.WriteLine("failed`t" + $a.Name + "`t" + $_.Exception.Message) }
    $writer.Flush()
}
$writer.Dispose()
""";

        /// <summary>Starts the script with Windows' administrator question (none when this process is elevated already) and
        /// reads its answers: "reset", "none" or "failed", a tab, the account's name. Null: the question was answered No or
        /// the step could not start.</summary>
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
