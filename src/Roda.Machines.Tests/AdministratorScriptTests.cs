// Roda addition (new file, 25 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Roda.Common;
using Xunit;

namespace Roda.Machines.Tests
{
    public class AdministratorScriptTests
    {
        // a command of each module the scripts use; they are only looked up here, never run
        private static readonly string[] Commands = { "Join-Path", "New-Object", "Add-LocalGroupMember", "Enable-WindowsOptionalFeature", "Get-NetFirewallRule" };

        [Fact]
        public void A_file_named_as_a_command_in_the_users_PATH_is_not_what_runs()
        {
            string folder = Directory.CreateTempSubdirectory("roda-path-").FullName;
            try
            {
                foreach (string command in Commands) File.WriteAllText(Path.Combine(folder, command + ".cmd"), "@echo off");
                Assert.All(Kinds("", folder), kind => Assert.Equal("Application", kind));   // the hole
                Assert.Equal(new[] { "Cmdlet", "Cmdlet", "Cmdlet", "Cmdlet", "Function" }, Kinds(AdministratorScript.OnlyWindowsCommands, folder));
            }
            finally { Directory.Delete(folder, true); }
        }

        private static string[] Kinds(string first, string folderInPath)
        {
            string script = first + string.Join("; ", Commands.Select(c => $"[Console]::WriteLine((Get-Command {c}).CommandType)"));
            var start = new ProcessStartInfo(Remote.PowerShellPath, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            start.Environment["PATH"] += ";" + folderInPath;
            using var p = Process.Start(start);
            string said = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return said.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
