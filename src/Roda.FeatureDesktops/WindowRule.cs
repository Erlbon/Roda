// Roda addition (new file, 7 Dec 2026, 1963B, 2151A). Licensed under the Apache License 2.0.
// Where a window may be: other windows are kept off a feature desktop's screen ("deny that screen to anyone else"),
// and a program on a kind's list always opens on that kind's screen. Pure, so it is tested without windows; the
// guard that watches real windows asks this and moves them.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    /// <summary>A program on a kind's list (a client profile, 1985C/1988A, says how its windows are recognised).</summary>
    public interface IFeatureProgram
    {
        string Kind { get; }

        /// <summary>True when a window of this program file (full path or name) or app id belongs to the program.</summary>
        bool Matches(string programPath, string appId);
    }

    /// <summary>What happened to the window.</summary>
    public enum WindowEvent
    {
        /// <summary>The window was shown for the first time.</summary>
        Opened,
        /// <summary>The user finished moving the window (a drag ended).</summary>
        Moved,
    }

    public enum WindowVerdict
    {
        /// <summary>Leave it where it is.</summary>
        Stay,
        /// <summary>Move it to the feature desktop's screen of its kind, without taking the focus (2151A).</summary>
        ToFeatureScreen,
        /// <summary>A stranger that opened on a feature screen: move it to the screen last worked on (1963B).</summary>
        ToLastScreen,
        /// <summary>A stranger dragged onto a feature screen: back to where the drag began (1963B).</summary>
        BackToDragStart,
        /// <summary>A stranger on a room that is one of Windows' desktops, with no free screen: move it to the ordinary desktop
        /// last worked on (2353A).</summary>
        ToOrdinaryDesktop,
    }

    public sealed class WindowFacts
    {
        public string ProgramPath { get; set; }
        public string AppId { get; set; }

        /// <summary>Roda's own windows (bars, panels, dialogs) are never moved.</summary>
        public bool IsRodaWindow { get; set; }

        /// <summary>The monitor the window is on now.</summary>
        public string MonitorId { get; set; }

        /// <summary>For a window owned by another (a dialog), the owner's program decides, not the dialog's.</summary>
        public string OwnerProgramPath { get; set; }
        public string OwnerAppId { get; set; }

        /// <summary>The kind of a session that reported from this window (an AI session in a terminal: "ai"), or
        /// null. A way of belonging besides the program lists (2298A, folded from the AI desktop).</summary>
        public string SessionKind { get; set; }
    }

    /// <summary>The program a reported session makes of its window (a terminal running an AI tool).</summary>
    public sealed class SessionProgram : IFeatureProgram
    {
        public SessionProgram(string kind) => Kind = kind;
        public string Kind { get; }
        public bool Matches(string programPath, string appId) => false;
    }

    public sealed class WindowDecision
    {
        public WindowVerdict Verdict { get; set; }

        /// <summary>The monitor to move to, for ToFeatureScreen and ToLastScreen.</summary>
        public string TargetMonitorId { get; set; }

        public static readonly WindowDecision Stay = new WindowDecision { Verdict = WindowVerdict.Stay };
    }

    public static class WindowRule
    {
        /// <summary>The program a window belongs to, or null when it is on no kind's list.</summary>
        public static IFeatureProgram ProgramOf(WindowFacts w, IEnumerable<IFeatureProgram> programs)
        {
            if (!string.IsNullOrEmpty(w.SessionKind)) return new SessionProgram(w.SessionKind);
            bool owned = !string.IsNullOrEmpty(w.OwnerProgramPath) || !string.IsNullOrEmpty(w.OwnerAppId);
            string path = owned ? w.OwnerProgramPath : w.ProgramPath;
            string appId = owned ? w.OwnerAppId : w.AppId;
            return programs.FirstOrDefault(p => p.Matches(path, appId));
        }

        /// <summary>The screen for a window that may not stay where it is: the one last worked on, unless that is a room by
        /// now or unplugged; then the first free one.</summary>
        public static string FreeMonitor(IEnumerable<string> connected, IReadOnlyCollection<FeatureDesktop> present, string lastWorkedMonitorId)
        {
            List<string> free = connected.Where(id => !present.Any(d => Same(d.MonitorId, id))).ToList();
            return free.Find(id => Same(id, lastWorkedMonitorId)) ?? free.FirstOrDefault();
        }

        /// <param name="present">The feature desktops whose monitor is connected now.</param>
        /// <param name="programs">The programs on every kind's list.</param>
        /// <param name="lastWorkedMonitorId">The free screen the user last worked on (a screen that is not a feature desktop).</param>
        /// <param name="dragStartMonitorId">For Moved: the monitor the window was on when the drag began.</param>
        public static WindowDecision Decide(WindowFacts w, WindowEvent what, IReadOnlyCollection<FeatureDesktop> present,
            IEnumerable<IFeatureProgram> programs, string lastWorkedMonitorId, string dragStartMonitorId = null)
        {
            if (w == null || w.IsRodaWindow || present == null || present.Count == 0) return WindowDecision.Stay;

            IFeatureProgram program = ProgramOf(w, programs ?? Enumerable.Empty<IFeatureProgram>());
            FeatureDesktop here = present.FirstOrDefault(d => Same(d.MonitorId, w.MonitorId));

            if (program != null)
            {
                bool OfItsKind(FeatureDesktop d) => string.Equals(d.Kind, program.Kind, StringComparison.OrdinalIgnoreCase);
                FeatureDesktop home = here != null && OfItsKind(here) ? here : present.FirstOrDefault(OfItsKind);   // a screen and a window may be of one kind

                // its own screen, or no screen of its kind now: it may be where it is (another kind's screen is
                // still not its place)
                if (home == null)
                    return here == null ? WindowDecision.Stay : Away(what, lastWorkedMonitorId, dragStartMonitorId, here);
                if (here == home) return WindowDecision.Stay;

                // 2151A: it opens on its kind's screen wherever it was started. Moving it away by hand later is
                // allowed, unless it was dragged onto another feature screen.
                if (what == WindowEvent.Opened)
                    return new WindowDecision { Verdict = WindowVerdict.ToFeatureScreen, TargetMonitorId = home.MonitorId };
                return here == null ? WindowDecision.Stay : Away(what, lastWorkedMonitorId, dragStartMonitorId, here);
            }

            return here == null ? WindowDecision.Stay : Away(what, lastWorkedMonitorId, dragStartMonitorId, here);
        }

        private static WindowDecision Away(WindowEvent what, string lastWorked, string dragStart, FeatureDesktop here)
        {
            if (what == WindowEvent.Moved && !string.IsNullOrEmpty(dragStart) && !Same(dragStart, here.MonitorId))
                return new WindowDecision { Verdict = WindowVerdict.BackToDragStart, TargetMonitorId = dragStart };
            // only rooms' screens are left
            if (lastWorked == null) return here.VirtualDesktop == null ? WindowDecision.Stay : new WindowDecision { Verdict = WindowVerdict.ToOrdinaryDesktop };
            return new WindowDecision { Verdict = WindowVerdict.ToLastScreen, TargetMonitorId = lastWorked };
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
