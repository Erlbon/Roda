// Roda addition (new file, 9 Dec 2026). Licensed under the Apache License 2.0.
// The rule behind ShellRelaunch (desktop build): when Roda runs beside Explorer, it should be Explorer's child, not the
// child of whatever started it. An AI thread's shell, a terminal or an installer can end and take its child processes
// with it; a Roda killed that way never puts Explorer's taskbar setting back (it stays on auto-hide, 1807A). So a Roda
// started by anything other than the shell's own Explorer asks that Explorer to start it again and ends at once.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public static class ShellRelaunchRule
    {
        /// <summary>Added to the command line of the copy Explorer starts, so it never starts itself again. Also a way to
        /// keep a copy where it is (a test harness that must own the process).</summary>
        public const string ViaShellArg = "/viashell=true";

        public static bool HasViaShellArg(IEnumerable<string> args) =>
            args != null && args.Any(a => a != null &&
                a.TrimStart('/', '-').Equals("viashell=true", StringComparison.OrdinalIgnoreCase));

        /// <summary>True when this Roda should ask Explorer to start it again.</summary>
        /// <param name="args">Roda's command line.</param>
        /// <param name="debuggerAttached">A debugger owns the process: never move it.</param>
        /// <param name="shellPid">The process that owns the shell window (GetShellWindow), or 0 for none.</param>
        /// <param name="shellName">That process's name without ".exe", or null.</param>
        /// <param name="parentPid">The process that started this one, or 0 when unknown.</param>
        /// <param name="parentName">Its name without ".exe", or null when it has already ended.</param>
        public static bool ShouldRelaunch(IEnumerable<string> args, bool debuggerAttached, int shellPid, string shellName,
            int parentPid, string parentName)
        {
            if (HasViaShellArg(args)) return false;           // already started by Explorer, or asked to stay
            if (SignInStartTask.HasSignInArg(args)) return false;   // started by Roda's own sign-in task: not a child of anything that may end
            if (debuggerAttached) return false;
            if (shellPid == 0) return false;                  // no shell yet: a logon start (the watchdog's case)
            if (!"explorer".Equals(shellName, StringComparison.OrdinalIgnoreCase)) return false;   // Roda is the shell
            if (parentPid == shellPid) return false;          // Explorer started it: nothing to fix
            if ("roda".Equals(parentName, StringComparison.OrdinalIgnoreCase)) return false;      // watchdog or a self-restart
            return true;   // a thread's shell, a terminal, an installer, a short-lived explorer.exe copy, or a parent already gone
        }

        /// <summary>The command line for the new copy: the same arguments, quoted where needed, plus ViaShellArg.</summary>
        public static string BuildArguments(IEnumerable<string> args)
        {
            var parts = (args ?? Enumerable.Empty<string>()).Where(a => a != null).Select(Quote).ToList();
            parts.Add(ViaShellArg);
            return string.Join(" ", parts);
        }

        private static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }
    }
}
