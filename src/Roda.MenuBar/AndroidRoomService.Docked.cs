// Roda addition (24 Dec 2026, 2664C, 4240A-4244A). Licensed under the Apache License 2.0, like the rest of this tree.
// An Android app docked in the program panel: Aesop Fenestra starts it with `launch --docked x,y,width,height` (no title bar,
// no taskbar button), and the panel keeps its window over the room's spot and hides it with the panel (4241A). The app keeps
// running while hidden, and its window is remembered here, since a hidden window cannot be found by its process any more.
// Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public sealed partial class AndroidRoomService
    {
        private sealed class DockedRun
        {
            public string Package;
            public int ProcessId;
            public IntPtr Window;
        }

        private readonly Dictionary<string, DockedRun> _docked = new Dictionary<string, DockedRun>(StringComparer.Ordinal);
        private string _shown;   // the package of the docked app the room shows now; null when none

        public bool CanDock => Can(AesopFenestraFeature.Docked);

        public AndroidTile Docked
        {
            get { lock (_gate) return _shown == null ? null : _apps.FirstOrDefault(a => a.Package == _shown); }
        }

        public IntPtr DockedWindow
        {
            get { lock (_gate) return _shown != null && _docked.TryGetValue(_shown, out DockedRun run) ? run.Window : IntPtr.Zero; }
        }

        public IReadOnlyList<IntPtr> DockedWindows
        {
            get { lock (_gate) return _docked.Values.Where(d => d.Window != IntPtr.Zero).Select(d => d.Window).ToList(); }
        }

        private bool IsDockedRunning(string package)
        {
            lock (_gate) return _docked.ContainsKey(package);
        }

        public void Dock(AndroidTile app, int x, int y, int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            if (TryShowDocked(app.Package)) return;
            if (IsBeingChanged(app.Package))
            {
                RodaMessage.Show(L("{0} is being updated. Open it again in a moment.", app.Name), L("Android apps"), RodaMessageImage.Information);
                return;
            }
            AesopFenestra engine = Engine();
            if (engine == null) { OfferAesopFenestra(); return; }
            lock (_gate) if (!_opening.Add(app.Package)) return;   // the second press of a double-click
            Task.Run(() => StartDocked(engine, app, (x, y, width, height)));
        }

        /// <summary>The app already runs docked: it becomes the one shown, and the one shown before is hidden.</summary>
        private bool TryShowDocked(string package)
        {
            IntPtr hide;
            lock (_gate)
            {
                if (!_docked.ContainsKey(package)) return false;
                hide = Show(package);
            }
            if (hide != IntPtr.Zero) ShowWindow(hide, 0);   // SW_HIDE
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        /// <summary>Makes the app the one shown; returns the window of the one shown before, to hide. Under the gate.</summary>
        private IntPtr Show(string package)
        {
            IntPtr before = _shown != null && _shown != package && _docked.TryGetValue(_shown, out DockedRun old) ? old.Window : IntPtr.Zero;
            _shown = package;
            return before;
        }

        public bool ShowDocked(IntPtr window)
        {
            string package;
            lock (_gate) package = _docked.Values.FirstOrDefault(d => d.Window == window)?.Package;
            return package != null && TryShowDocked(package);
        }

        private void StartDocked(AesopFenestra engine, AndroidTile app, (int X, int Y, int Width, int Height) place)
        {
            try
            {
                string errorFile = engine.Can(AesopFenestraFeature.ErrorFile) ? Path.Combine(Path.GetTempPath(), "roda-launch-" + Guid.NewGuid().ToString("N") + ".txt") : null;
                Process started = engine.Launch(app.Package, (AndroidSize)(int)app.Size, errorFile, place);
                var run = new DockedRun { Package = app.Package, ProcessId = started.Id };
                IntPtr hide;
                lock (_gate) { _docked[app.Package] = run; hide = Show(app.Package); }
                if (hide != IntPtr.Zero) ShowWindow(hide, 0);
                started.Exited += (s, e) => DockedEnded(run, app, errorFile);
                started.EnableRaisingEvents = true;
                Changed?.Invoke(this, EventArgs.Empty);
                FindDockedWindow(started, run);
                Refresh();   // the running mark
            }
            catch (Exception ex)
            {
                Ui(() => RodaMessage.Show(L("{0} could not be started: {1}", app.Name, ex.Message), L("Android apps"), RodaMessageImage.Error));
            }
            finally { lock (_gate) _opening.Remove(app.Package); }
        }

        /// <summary>The window comes a moment after the program starts, on a slow PC or a heavy app after a long while; it is
        /// looked for as long as the app runs, and kept, hidden or not, from then on.</summary>
        private void FindDockedWindow(Process started, DockedRun run)
        {
            for (int i = 0; ; i++)
            {
                if (i == 300) ShellLogger.Warning($"Android room: {run.Package} showed no docked window in 30 seconds, still looking");
                System.Threading.Thread.Sleep(i < 300 ? 100 : 1000);
                try
                {
                    if (started.HasExited) return;
                    lock (_gate)
                        if (!_docked.TryGetValue(run.Package, out DockedRun current) || current != run) return;   // it left the dock meanwhile
                    started.Refresh();
                    IntPtr window = started.MainWindowHandle;
                    if (window == IntPtr.Zero) window = BoxedWindow(started.Id);
                    if (window == IntPtr.Zero) continue;
                    bool hidden;
                    lock (_gate)
                    {
                        if (!_docked.TryGetValue(run.Package, out DockedRun now) || now != run) return;
                        run.Window = window;
                        hidden = _shown != run.Package;
                    }
                    if (hidden) ShowWindow(window, 0);
                    Changed?.Invoke(this, EventArgs.Empty);
                    return;
                }
                catch (InvalidOperationException) { return; }
            }
        }

        /// <summary>Aesop Fenestra runs an app with native code in a second process, inside a Windows box, and the window is
        /// that process's.</summary>
        private static IntPtr BoxedWindow(int startedId)
        {
            IntPtr window = IntPtr.Zero;
            foreach (Process p in AesopFenestraProcesses())
                using (p)
                    if (window == IntPtr.Zero && Remote.ParentOf(p.Id) == startedId) window = p.MainWindowHandle;
            return window;
        }

        private void DockedEnded(DockedRun run, AndroidTile app, string errorFile)
        {
            lock (_gate)
            {
                if (_docked.TryGetValue(run.Package, out DockedRun now) && now == run) _docked.Remove(run.Package);
                if (_shown == run.Package) _shown = null;
            }
            if (errorFile != null) SayWhyItClosed(app, errorFile);
            Changed?.Invoke(this, EventArgs.Empty);
            Refresh();
        }

        private IntPtr DockedWindowOf(string package)
        {
            lock (_gate) return _docked.TryGetValue(package, out DockedRun run) ? run.Window : IntPtr.Zero;
        }

        /// <summary>Asks the app to close. A docked app's window may be hidden, and a hidden window is not its process's main
        /// window, so the message goes to the window kept here.</summary>
        private static void CloseApp(Process p, string package)
        {
            IntPtr window = _instance?.DockedWindowOf(package) ?? IntPtr.Zero;
            if (window != IntPtr.Zero) PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE
            else p.CloseMainWindow();
        }

        /// <summary>"Open in its own window" on an app that runs docked (4243A): it keeps running and gets its title bar back. A
        /// style bit set from outside does nothing, so Aesop Fenestra is told by a window message; the window comes forward
        /// and the panel closes, as for an app started in a window of its own.</summary>
        private void LeaveDock(string package, bool bringForward = true)
        {
            IntPtr window;
            lock (_gate)
            {
                if (!_docked.TryGetValue(package, out DockedRun run) || run.Window == IntPtr.Zero) return;
                window = run.Window;
                _docked.Remove(package);
                if (_shown == package) _shown = null;
            }
            PostMessage(window, RegisterWindowMessage(AesopFenestraArgs.UndockMessage), IntPtr.Zero, IntPtr.Zero);
            SetWindowPos(window, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);   // HWND_NOTOPMOST; no move, no size, no activation, show
            if (bringForward) ToFront(window);
        }

        public void LeaveDocks() => LeaveDocks(bringForward: true);

        /// <param name="bringForward">False when Roda ends: the windows are shown, but the UI thread is not asked for anything.</param>
        private void LeaveDocks(bool bringForward)
        {
            string[] packages;
            lock (_gate) packages = _docked.Keys.ToArray();
            foreach (string package in packages) LeaveDock(package, bringForward);
        }

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        /// <summary>The process of an app that runs docked, also while its window is hidden; the caller disposes it.</summary>
        private Process DockedProcess(string package)
        {
            int id;
            lock (_gate)
            {
                if (!_docked.TryGetValue(package, out DockedRun run)) return null;
                id = run.ProcessId;
            }
            try { return Process.GetProcessById(id); }
            catch (ArgumentException) { return null; }
        }

        // ---- Where an app opens (2664C, 4242A) ----

        private Dictionary<string, int> Places()
        {
            try
            {
                return string.IsNullOrWhiteSpace(_settings.AndroidPlaces) ? new Dictionary<string, int>()
                    : JsonSerializer.Deserialize<Dictionary<string, int>>(_settings.AndroidPlaces) ?? new Dictionary<string, int>();
            }
            catch { return new Dictionary<string, int>(); }
        }

        public void SetPlace(AndroidTile app, AndroidPlace place)
        {
            Dictionary<string, int> places = Places();
            if (place == AndroidPlace.Auto) places.Remove(app.Package); else places[app.Package] = (int)place;
            _settings.AndroidPlaces = places.Count == 0 ? "" : JsonSerializer.Serialize(places);
            lock (_gate)
            {
                AndroidTile t = _apps.FirstOrDefault(a => a.Package == app.Package);
                if (t != null) t.Place = place;
            }
            app.Place = place;
            if (place == AndroidPlace.OwnWindow && IsDockedRunning(app.Package))
            {
                LeaveDock(app.Package);
                Refresh();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
#endif
