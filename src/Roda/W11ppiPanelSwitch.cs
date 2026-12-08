#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Roda.InfoStamp;

namespace Roda
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 2025A in 2025D): "Roda.exe /w11ppi-panel off" or "on" switches W11PPI's info-panel
    /// task for the whole PC and starts nothing else. The stamp's alert and settings page run it with administrator
    /// rights (Windows asks first). Off writes a note in %ProgramData%\Roda\w11ppi-panel-off.txt, so "on" and Roda's
    /// uninstaller know Roda did it and switch it back on; on removes the note. Exit 0 = done.
    /// </summary>
    internal static class W11ppiPanelSwitch
    {
        public static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int i = Array.FindIndex(args ?? new string[0], a => string.Equals(a, "/w11ppi-panel", StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            string what = i + 1 < args.Length ? args[i + 1].ToLowerInvariant() : "";
            if (what != "on" && what != "off")
            {
                exitCode = W11ppiHandover.SwitchBadArgument;
                return true;
            }
            bool on = what == "on";
            exitCode = Switch(on);
            return true;
        }

        private static int Switch(bool on)
        {
            string note = W11ppiHandover.OffNotePath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), W11ppiHandover.TaskSwitchArguments(on))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using Process p = Process.Start(psi);
                if (!p.WaitForExit(20000)) return W11ppiHandover.SwitchTimedOut;   // 8 Dec 2026: a code per reason
                if (p.ExitCode != 0) return W11ppiHandover.SwitchTaskRefused;

                if (on)
                {
                    if (File.Exists(note)) File.Delete(note);
                    // the panel draws again at once rather than in up to ten minutes
                    using Process run = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                        $"/Run /TN \"{W11ppiHandover.TaskName}\"") { UseShellExecute = false, CreateNoWindow = true });
                    run?.WaitForExit(10000);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(note));
                    File.WriteAllText(note,
                        $"Roda switched W11PPI's info panel task ({W11ppiHandover.TaskName}) off on {DateTime.Now:yyyy-MM-dd HH:mm} " +
                        $"for {Environment.UserDomainName}\\{Environment.UserName}, because Roda draws its own info stamp (Roda card 2025A).\r\n" +
                        "\"Give the panel back to W11PPI\" in Roda's desktop settings, or removing Roda, switches it on again and deletes this file.\r\n");
                }
                return 0;
            }
            catch (Exception)
            {
                return W11ppiHandover.SwitchError;
            }
        }
    }
}
#endif
