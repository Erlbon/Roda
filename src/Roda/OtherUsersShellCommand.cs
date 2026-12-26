// Roda addition (new file, 26 Dec 2026, card 1859A, second half). Licensed under the Apache License 2.0.
#if !RODAPE
using System;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using Roda.Common;

namespace Roda
{
    /// <summary>
    /// "Roda.exe /shells-back &lt;the Roda.exe that is being removed&gt; &lt;result file&gt; list|ask|quiet" (the uninstaller) starts
    /// nothing and shows nothing. Other accounts on the PC that chose Roda as their shell get Explorer back
    /// (<see cref="OtherUsersShell"/>). The result file holds account names, one a line, with F or R in front.
    ///   list   writes the other accounts that have a profile; exit 1 when there are any (their shell cannot be read without
    ///          administrator rights, so this is as far as it can see), else 0
    ///   ask    as quiet, and Windows may ask for administrator rights
    ///   quiet  runs only when this process has administrator rights already (a silent uninstall never waits at a question)
    /// Exit for ask and quiet: 0 every account is done (or none has Roda as its shell), 1 the accounts in the file could not
    /// be put back, 2 nothing was tried (rights not given or not asked) and the file lists every other account, 3 all done,
    /// but Windows kept the registry of the accounts marked R in the file open.
    /// </summary>
    internal static class OtherUsersShellCommand
    {
        public static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int i = Array.FindIndex(args ?? new string[0], a => string.Equals(a, "/shells-back", StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            string roda = i + 3 < args.Length ? args[i + 1] : null;
            string file = i + 3 < args.Length ? args[i + 2] : null;
            string mode = i + 3 < args.Length ? args[i + 3].ToLowerInvariant() : null;
            if (roda == null || !Path.IsPathRooted(roda) || !string.Equals(Path.GetFileName(roda), "Roda.exe", StringComparison.OrdinalIgnoreCase)
                || !Path.IsPathRooted(file) || (mode != "list" && mode != "ask" && mode != "quiet"))
            {
                exitCode = 2;
                return true;
            }

            using WindowsIdentity me = WindowsIdentity.GetCurrent();
            var accounts = OtherUsersShell.OtherAccounts(Registry.LocalMachine, me.User.Value);
            if (mode == "list")
            {
                Write(file, accounts.Select(a => "F" + a.Name));
                exitCode = accounts.Count > 0 ? 1 : 0;
                return true;
            }

            var outcome = OtherUsersShell.Run(Path.GetFullPath(roda), me.User.Value, accounts, mode == "ask");
            Write(file, outcome.Failed.Select(n => "F" + n).Concat(outcome.Restart.Select(n => "R" + n)));
            exitCode = outcome.Status switch
            {
                OtherUsersShell.Status.NotAllDone => 1,
                OtherUsersShell.Status.NotRun => 2,
                _ => outcome.Restart.Count > 0 ? 3 : 0,
            };
            return true;
        }

        // The installer reads it as it reads the Spoke manager's list: UTF-16LE without a mark, a line each (FileReadUTF16LE).
        // F: an account Explorer could not be put back for (with "list": every other account). R: Explorer is back, but
        // Windows kept its registry open, so the PC must restart before it signs in.
        private static void Write(string file, System.Collections.Generic.IEnumerable<string> lines) =>
            File.WriteAllText(file, string.Concat(lines.Select(l => l + "\r\n")), new UnicodeEncoding(false, false));
    }
}
#endif
