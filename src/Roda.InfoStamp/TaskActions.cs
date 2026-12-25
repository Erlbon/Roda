// Roda addition (21 Dec 2026, cards 3963A-3967A). Licensed under the Apache License 2.0, like the rest of this tree.
// What the task manager does to a task: how risky ending it is, a gentle end (the windows are asked to close), a forced
// end, the same for a whole tree, a retry with administrator rights, and the administrator prompt. Every end checks the
// start time first: Windows reuses task numbers, and a number now may belong to another program than the one on screen.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Roda.InfoStamp
{
    /// <summary>How careful an end must be (3964A).</summary>
    public enum EndRisk
    {
        /// <summary>Ending it ends Windows (a blue screen or a restart): not offered.</summary>
        Core,
        /// <summary>It is Roda itself, the desktop and the bars: asked first.</summary>
        Roda,
        /// <summary>A Windows service or system task (session 0): asked first.</summary>
        System,
        Normal,
    }

    public enum EndResult
    {
        Ended,
        /// <summary>Windows refused: the task belongs to another user or to the system.</summary>
        Denied,
        /// <summary>It was gone already.</summary>
        Gone,
        /// <summary>That number now belongs to another program: nothing was ended.</summary>
        Replaced,
    }

    public static class TaskActions
    {
        private static readonly HashSet<string> CoreNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Registry", "Secure System", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass",
        };

        public static EndRisk Classify(RunningTask task, int ownPid)
        {
            if (task.Pid <= 4 || CoreNames.Contains(task.Name)) return EndRisk.Core;
            if (task.Pid == ownPid) return EndRisk.Roda;
            if (task.SessionId == 0) return EndRisk.System;
            return EndRisk.Normal;
        }

        /// <summary>The tree's risk is the worst of its tasks.</summary>
        public static EndRisk Classify(IEnumerable<RunningTask> tasks, int ownPid) => tasks.Select(t => Classify(t, ownPid)).Min();

        /// <summary>Asks the task's windows to close, as the close button does; false when it has none (only a forced end stops it then).</summary>
        public static bool EndGently(RunningTask task)
        {
            EndResult same = Same(task, out Process process);
            process?.Dispose();
            return same == EndResult.Ended && TaskWindows.AskToClose(task.Pid) > 0;
        }

        /// <summary>Stops the task at once (and, with <paramref name="tree"/>, every task it started); it saves nothing.</summary>
        public static EndResult EndNow(RunningTask task, bool tree)
        {
            EndResult same = Same(task, out Process process);
            if (same != EndResult.Ended) return same;
            using (process)
            {
                try
                {
                    process.Kill(tree);
                    return EndResult.Ended;
                }
                catch (Win32Exception)
                {
                    return EndResult.Denied;
                }
                catch (InvalidOperationException)
                {
                    return EndResult.Gone;
                }
            }
        }

        /// <summary>Is the number still the task we show? Ended here means yes; the process is given back for the caller to use.</summary>
        private static EndResult Same(RunningTask task, out Process process)
        {
            process = null;
            try
            {
                process = Process.GetProcessById(task.Pid);
                if (!task.Started.HasValue) return EndResult.Ended;
                return Math.Abs((process.StartTime - task.Started.Value).TotalSeconds) < 2 ? EndResult.Ended : Replace(ref process);
            }
            catch (ArgumentException)
            {
                return EndResult.Gone;
            }
            catch (Win32Exception)
            {
                process?.Dispose();
                process = null;
                return EndResult.Denied;
            }
            catch (InvalidOperationException)
            {
                process?.Dispose();
                process = null;
                return EndResult.Gone;
            }
        }

        private static EndResult Replace(ref Process process)
        {
            process.Dispose();
            process = null;
            return EndResult.Replaced;
        }

        // ---- administrator rights (3965A) ----

        /// <summary>The PowerShell the prompts and retries use: PowerShell 7 when it is installed, else the one Windows has (3967A).</summary>
        public static string PowerShellPath()
        {
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try
                {
                    string pwsh = Path.Combine(dir.Trim().Trim('"'), "pwsh.exe");
                    if (File.Exists(pwsh)) return pwsh;
                }
                catch (ArgumentException)
                {
                    // a malformed entry in PATH
                }
            }
            return Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        }

        /// <summary>The script that ends the given tasks, deepest first, each only if its start time still matches.</summary>
        public static string EndScript(IEnumerable<RunningTask> tasks)
        {
            var sb = new StringBuilder();
            foreach (RunningTask t in tasks.Where(t => t.Started.HasValue))
            {
                sb.Append("$p = Get-Process -Id ").Append(t.Pid).Append(" -ErrorAction SilentlyContinue; ");
                sb.Append("if ($p -and [math]::Abs(($p.StartTime.Ticks - ").Append(t.Started.Value.Ticks).Append(") / 1e7) -lt 2) { Stop-Process -Id ")
                  .Append(t.Pid).Append(" -Force }; ");
            }
            return sb.ToString();
        }

        /// <summary>Ends the tasks through one administrator question. False when the user declined it.</summary>
        public static bool EndAsAdministrator(IEnumerable<RunningTask> tasks)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(Roda.Common.AdministratorScript.OnlyWindowsCommands + EndScript(tasks)));
            return StartAsAdministrator(PowerShellPath(), "-NoProfile -WindowStyle Hidden -EncodedCommand " + encoded, true);
        }

        /// <summary>The administrator prompt (3966C): PowerShell, kept open.</summary>
        public static bool OpenAdministratorPrompt() => StartAsAdministrator(PowerShellPath(), "-NoExit", false);

        /// <summary>"Run new task" (3966C): the text is a program and its arguments, as in the Windows Run box.</summary>
        public static bool RunTask(string command, bool administrator)
        {
            var (program, arguments) = SplitCommand(command);
            if (program.Length == 0) return false;
            return administrator ? StartAsAdministrator(program, arguments, false) : Start(program, arguments);
        }

        /// <summary>A program in quotes, or the text up to the first space, and the rest as its arguments; the whole text when it is a file.</summary>
        public static (string Program, string Arguments) SplitCommand(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return ("", "");
            if (text[0] == '"')
            {
                int close = text.IndexOf('"', 1);
                return close < 0 ? (text.Trim('"'), "") : (text.Substring(1, close - 1), text.Substring(close + 1).Trim());
            }
            if (File.Exists(text)) return (text, "");
            int space = text.IndexOf(' ');
            return space < 0 ? (text, "") : (text.Substring(0, space), text.Substring(space + 1).Trim());
        }

        private static bool Start(string program, string arguments)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = true })) return true;
            }
            catch (Win32Exception)
            {
                return false;
            }
        }

        private static bool StartAsAdministrator(string program, string arguments, bool hidden)
        {
            try
            {
                var info = new ProcessStartInfo(program, arguments) { UseShellExecute = true, Verb = "runas" };
                if (hidden) info.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process.Start(info)) return true;
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                return false;   // the administrator question was declined
            }
        }
    }
}
