// Roda addition (11 Dec 2026, card 2691A; worklist W10). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Reflection;
using System.Windows.Threading;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Common.Logging;
using ManagedShell.WindowsTray;

namespace Roda.Common
{
    /// <summary>
    /// Slows down the two 100 ms timers inside ManagedShell (the Cairo library), which woke an idle Roda about 18 times
    /// a second (2691A): <c>ExplorerHelper.taskbarMonitor</c> (is Explorer's taskbar showing again?) and
    /// <c>TrayService.trayMonitor</c> (is our tray window still the one on top?). Both are private readonly
    /// DispatcherTimers made when the object is made, and nothing in the package lets us change the interval, so it is
    /// set through reflection, once, right after the ShellManager is made. If a package update renames a field, the
    /// change is logged and skipped: the timers then keep their own 100 ms. A test names both fields
    /// (ShellTimersTests), so an update is noticed. Both checks only look at Explorer's windows, so a second is plenty.
    /// An upstream suggestion for event-based checks is in the works.
    /// </summary>
    public static class ShellTimers
    {
        public const string TaskbarField = "taskbarMonitor";
        public const string TrayField = "trayMonitor";

        public static readonly TimeSpan SlowInterval = TimeSpan.FromSeconds(1);

        /// <summary>Slows both timers. Returns how many were changed (0 to 2); never throws.</summary>
        public static int Slow(ShellManager shell)
        {
            if (shell == null) return 0;
            int n = 0;
            if (Patch(shell.ExplorerHelper, TaskbarField, SlowInterval)) n++;
            if (Patch(shell.TrayService, TrayField, SlowInterval)) n++;   // null when the notification area is switched off
            return n;
        }

        /// <summary>Sets the interval of the DispatcherTimer in the named private field of <paramref name="target"/>.
        /// False (and a log line) when the object, the field or its type is not what 0.0.374 had.</summary>
        public static bool Patch(object target, string field, TimeSpan interval)
        {
            if (target == null) return false;
            try
            {
                FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f?.GetValue(target) is DispatcherTimer timer)
                {
                    timer.Interval = interval;   // takes effect from the next tick, started or not
                    return true;
                }
                ShellLogger.Warning($"ShellTimers: no DispatcherTimer field '{field}' in {target.GetType().FullName}; ManagedShell changed, its timer keeps 100 ms");
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ShellTimers: could not slow '{field}': {ex.Message}");
            }
            return false;
        }
    }
}
