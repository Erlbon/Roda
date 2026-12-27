// Roda addition (new file, 7 Dec 2026, folded from the AI desktop for every kind: 2295A, 2297A, 2301A). Licensed under
// the Apache License 2.0.
// Putting the windows in their places, the strip of live pictures, and the windows Roda may not move.
//   Placing: by what the eye sees (DWM's extended frame bounds), so Windows 11's invisible borders fall outside the
//     place; a window that will not take its size is tried three times, then left. In the front and strip layouts the
//     ones behind are stacked right under the large one, in their order, so a click on a picture, alt-tab or the bar
//     swaps one in without moving the others.
//   The strip (2297A): live pictures (DWM thumbnails) of the windows waiting behind the large one; a click swaps one in.
//   Windows Roda may not move (an administrator's window, tried live 7 Dec 2026: Windows answers "access denied"): one
//     note in the action centre for all of them in a room, saying why (UnmovableWindows), the kind's windows and the
//     strip kept above such a window while it is not the one in use, and forgotten (off the note) once it is closed or
//     moved off by hand, so it is tried again if it comes back.

using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private sealed class Placed
        {
            public Box Target;
            public int Tries;
        }

        private readonly Dictionary<IntPtr, Placed> _placed = new Dictionary<IntPtr, Placed>();
        private readonly Dictionary<FeatureDesktop, string> _layoutKeys = new Dictionary<FeatureDesktop, string>();
        private readonly Dictionary<FeatureDesktop, StripWindow> _strips = new Dictionary<FeatureDesktop, StripWindow>();

        private static System.Drawing.Rectangle Rect(Box b) => new System.Drawing.Rectangle(b.Left, b.Top, b.Width, b.Height);

        private static Box BoxOf(System.Drawing.Rectangle r) => new Box(r.Left, r.Top, r.Width, r.Height);

        private static int Distance(System.Drawing.Rectangle a, Box b) =>
            Math.Max(Math.Max(Math.Abs(a.Left - b.Left), Math.Abs(a.Top - b.Top)), Math.Max(Math.Abs(a.Right - b.Right), Math.Abs(a.Bottom - b.Bottom)));

        /// <summary>Puts each window in its place: the large one first and on top, the ones behind right under it.</summary>
        private void PlaceAll(FeatureDesktop d, List<IntPtr> windows, LayoutPlan plan)
        {
            string key = string.Join(",", windows.Select(w => w.ToInt64())) + "|" + d.Layout + "|" + plan.Large + "|" + string.Join(";", plan.Tiles);
            _layoutKeys.TryGetValue(d, out string was);
            bool changed = key != was;
            _layoutKeys[d] = key;

            for (int i = 0; i < windows.Count; i++)
            {
                IntPtr h = windows[i];
                if (d.Window != null && FillsScreen(h)) continue;   // a film in full screen, over the room's window too
                int cut = TabRowCutOf(h.ToInt64());
                Box want = Layouts.WithCutAbove(Layouts.Spread(d.Layout) ? plan.Tiles[i] : plan.Large, cut);
                if (!_placed.TryGetValue(h, out Placed p)) _placed[h] = p = new Placed { Target = want };
                if (p.Target != want) { p.Target = want; p.Tries = 0; }
                bool off = Distance(WinApi.VisibleRect(h), want) > 4;
                if (!off) p.Tries = 0;
                if (!changed && !off) continue;
                if (!WinApi.Answers(h)) continue;   // the safety scan comes back to it
                if (!changed && off && ++p.Tries > 3) continue;   // a window that will not take the size: no fight
                bool stack = changed && d.Layout != FeatureLayout.Grid && d.Window == null;   // a room in a window: StackRoom
                IntPtr after = i == 0 ? IntPtr.Zero /* HWND_TOP */ : windows[i - 1];
                try
                {
                    WinApi.Place(h, Rect(want), after, stack);
                    if (cut > 0) WinApi.ClipTop(h, cut);   // the region follows the new size
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: could not place a window: " + ex.Message); }
            }
        }

        private static bool FillsScreen(IntPtr hwnd)
        {
            System.Drawing.Rectangle seen = WinApi.VisibleRect(hwnd);
            return seen.Contains(Rect(Native.ScreenOf(hwnd).Bounds)) && !WinApi.IsZoomed(hwnd);
        }

        /// <summary>Forgets the places of windows no longer laid out on any feature screen.</summary>
        private void ForgetPlacesExcept(ISet<IntPtr> laidOut)
        {
            foreach (IntPtr w in _placed.Keys.Where(w => !laidOut.Contains(w)).ToList()) _placed.Remove(w);
        }

        /// <summary>2297A: the strip of live pictures of the windows behind the large one.</summary>
        private void ShowStrip(FeatureDesktop d, List<IntPtr> windows, LayoutPlan plan)
        {
            if (d.Layout != FeatureLayout.LargeWithStrip || windows.Count < 2 || plan.Strip.IsEmpty)
            {
                if (_strips.TryGetValue(d, out StripWindow hidden)) hidden.HideStrip();
                return;
            }
            try
            {
                if (!_strips.TryGetValue(d, out StripWindow strip)) _strips[d] = strip = new StripWindow(this);
                strip.Show(Rect(plan.Strip), plan.Slots.Select(Rect).ToList(), windows.Skip(1).Select(w => w.ToInt64()).ToList(), raise: d.Window == null);
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: the strip: " + ex.Message); }
        }

        /// <summary>The strip window of a desktop while it shows, else zero.</summary>
        private IntPtr StripHandle(FeatureDesktop d) =>
            _strips.TryGetValue(d, out StripWindow s) && s.Visible && s.IsHandleCreated ? s.Handle : IntPtr.Zero;

        private void CloseStrip(FeatureDesktop d)
        {
            if (!_strips.Remove(d, out StripWindow strip)) return;
            try { strip.Close(); strip.Dispose(); }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing a strip: " + ex.Message); }
        }

        private void CloseStrips()
        {
            foreach (FeatureDesktop d in _strips.Keys.ToList()) CloseStrip(d);
        }

        #region Windows Roda may not move

        private readonly UnmovableWindows _cannotMove = new UnmovableWindows();

        /// <summary>Raised to put a note in the action centre: key, source, title, message (the shell extension posts it).</summary>
        public event Action<string, string, string, string> Note;

        /// <summary>Raised when a note says something else but is not news: key, title, message.</summary>
        public event Action<string, string, string> NoteReworded;

        /// <summary>Raised to take a note away again, by its key.</summary>
        public event Action<string> NoteGone;

        /// <summary>After a stranger was moved off a feature screen: if it is still there, Windows did not let Roda move
        /// it. The kind's windows are kept above it from now on, and TellCannotMove says so.</summary>
        private void CheckMovedOff(IntPtr h, string featureMonitor)
        {
            if (!IsWindow(h) || _cannotMove.Contains(h)) return;
            string on = PlaceOf(h);
            if (!string.Equals(on, featureMonitor, StringComparison.OrdinalIgnoreCase) || _set.ForMonitor(on) == null) return;
            CannotMove(h, _set.ForMonitor(on));
        }

        private void CannotMove(IntPtr h, FeatureDesktop room)
        {
            string title = WinApi.Title(h);
            if (string.IsNullOrWhiteSpace(title)) title = "A window";
            _cannotMove.Add(h, title, FeatureKinds.DisplayName(room.Kind), Roda.Interop.WindowInterop.IsElevated(WinApi.Pid(h)) == true);
        }

        /// <summary>Brings the notes in the status panel up to date. The safety scan calls it once at its end, so many windows
        /// found together give one note.</summary>
        private void TellCannotMove()
        {
            try
            {
                _cannotMove.Tell(
                    (key, title, message) => Note?.Invoke(key, "Rooms", title, message),
                    (key, title, message) => NoteReworded?.Invoke(key, title, message),
                    key => NoteGone?.Invoke(key));
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: note: " + ex.Message); }
        }

        /// <summary>Forgets a window Roda could not move once it is gone or off every feature screen.</summary>
        private void ForgetLeftCannotMove() => _cannotMove.Keep(h => IsWindow(h) && IsFeatureScreen(Native.ScreenOf(h).Device));

        private void ForgetAllCannotMove()
        {
            _cannotMove.Keep(_ => false);
            TellCannotMove();
        }

        /// <summary>Puts the desktop's windows (the large one last, so it ends on top) and its strip back above a
        /// window Roda could not move, when that window has come above them and is not the one in use. HWND_TOP does
        /// nothing while Roda is not the program in use; "always on top" and straight back does (RaiseFromBehind).</summary>
        private void KeepAboveUnmovable(FeatureDesktop d, List<IntPtr> windowsTopDown)
        {
            WindowOrder order = OrderOf(d);
            if (_cannotMove.Count == 0 || order.Count == 0) return;
            if (_cannotMove.Contains(Native.GetForegroundWindow())) return;   // in use: it may be in front
            int front = windowsTopDown.IndexOf(new IntPtr(order.Front));
            bool covered = windowsTopDown.Take(front < 0 ? 0 : front)
                .Any(w => _cannotMove.Contains(w) && !Native.IsIconic(w)
                          && string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase));
            if (!covered) return;
            List<long> all = order.All.ToList();
            for (int i = all.Count - 1; i >= 0; i--) WinApi.RaiseFromBehind(new IntPtr(all[i]));
            if (_strips.TryGetValue(d, out StripWindow strip)) strip.RaiseStrip();
        }

        #endregion

        /// <summary>11 Dec 2026, the owner: Roda Settings (and Roda's other windows with a title bar) may be on a feature
        /// desktop. One that was in front of the kind's windows before a layout is in front of them after it.</summary>
        private void KeepRodaWindowsInFront(FeatureDesktop d, List<IntPtr> topDownBefore, List<IntPtr> laidOut)
        {
            if (laidOut.Count == 0) return;
            List<IntPtr> roda = topDownBefore.TakeWhile(w => !laidOut.Contains(w)).Where(w =>
                WinApi.Pid(w) == (uint)Environment.ProcessId
                && (Native.Style(w) & Native.WS_CAPTION) == Native.WS_CAPTION
                && !Native.IsIconic(w)
                && string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase)).ToList();
            if (roda.Count == 0) return;
            List<IntPtr> now = TopWindows();
            int firstLaidOut = now.FindIndex(laidOut.Contains);
            if (firstLaidOut < 0 || roda.All(w => now.IndexOf(w) < firstLaidOut)) return;
            for (int i = roda.Count - 1; i >= 0; i--)
                Native.SetWindowPos(roda[i], IntPtr.Zero /* HWND_TOP */, 0, 0, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOMOVE | Native.SWP_NOACTIVATE);
        }
    }
}
