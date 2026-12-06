using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using ManagedShell;
using ManagedShell.AppBar;
using Microsoft.Win32;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Runs the action centre: the alert store, the panel, the toast, and the timer that watches the pointer.
    /// Start and Stop on the UI thread. One per Roda process.
    /// </summary>
    public sealed class ActionCentreHost
    {
        private static ActionCentreHost _instance;

        /// <summary>Null until Start. Sources (disk, CPU, Windows Update) post their alerts here.</summary>
        public static ActionCentreHost Instance => _instance;

        public AlertCenter Center { get; } = new AlertCenter();

        private readonly IActionCentreOptions _options;
        private readonly EdgeTrigger _trigger = new EdgeTrigger();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private PanelWindow _panel;
        private AlertSources _sources;
        private int _tick;

        private readonly Action<string> _runCommand;
        private readonly Func<BarObject, UIElement> _createObject;
        private bool _objectDrag;

        // The reserved strips (1795A): one per screen with a free right edge (1797A). Without a ShellManager (the
        // preview rig) there are none, and the last 2 pixels of the primary screen open the panel as before.
        private readonly ShellManager _shell;
        private readonly List<EdgeStrip> _strips = new List<EdgeStrip>();
        private EdgeStrip _current;   // the strip whose screen the panel opens on

        // Where the full-screen programs are (device pixels): the panel stays shut only on their screens.
        private List<System.Drawing.Rectangle> _fullscreenWindows = new List<System.Drawing.Rectangle>();

        /// <summary>Where the five objects sit now (1761).</summary>
        public Placements Placements { get; private set; }

        /// <summary>Raised after an object moved, from the panel, the menu bar or the settings page.</summary>
        public event EventHandler PlacementsChanged;

        private ActionCentreHost(IActionCentreOptions options, Action<string> runCommand, Func<BarObject, UIElement> createObject, ShellManager shell)
        {
            _options = options;
            _shell = shell;
            _runCommand = runCommand;
            _createObject = createObject;
            Placements = Placements.Parse(options.Placements);
            _options.PlacementsChanged += (s, e) =>
            {
                Placements fresh = Placements.Parse(_options.Placements);
                if (fresh.ToString() == Placements.ToString()) return;   // our own save coming back
                Placements = fresh;
                PlacementsChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        /// <summary>The live control for an object in the panel (null = the stand-in).</summary>
        internal UIElement CreateObject(BarObject o) => _createObject?.Invoke(o);

        /// <summary>Moves an object between the bars (1765). Saves the place; both bars rebuild from the saved text.</summary>
        public void MoveObject(BarObject o, BarPlace place)
        {
            if (!Placements.Move(o, place)) return;
            _options.Placements = Placements.ToString();   // the settings change makes the menu bar rebuild
            PlacementsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>While an object is being dragged the panel may open at the edge even with a mouse button held.</summary>
        internal void SetObjectDrag(bool on) => _objectDrag = on;

        /// <param name="runCommand">Runs a Roda command by identifier (the power strip: Sleep, LogOff, Restart, ShutDown). May be null.</param>
        /// <param name="createObject">Makes the live control for an object sitting in the panel (Wi-Fi, volume, battery). May be null.</param>
        /// <param name="shell">Roda's ShellManager: the reserved strips are app bars through it. Null = no strips.</param>
        public static ActionCentreHost Start(IActionCentreOptions options, Action<string> runCommand = null, Func<BarObject, UIElement> createObject = null, ShellManager shell = null)
        {
            if (_instance != null) return _instance;
            var host = new ActionCentreHost(options, runCommand, createObject, shell);
            _instance = host;      // before Begin: the panel's strip asks for the host while it is built
            host.Begin();
            return host;
        }

        public static void Stop()
        {
            _instance?.End();
            _instance = null;
        }

        private void Begin()
        {
            Center.SetManualDnd(_options.DoNotDisturb);
            _panel = new PanelWindow(Center, _options);
            _panel.CommandRequested += id =>
            {
                // the panel closes first, so the confirmation dialog is not hidden behind it
                if (!_options.Pinned) Close();
                _runCommand?.Invoke(id);
            };
            _panel.PinChanged += OnPinChanged;
            Center.ToastRequested += OnToast;
            BuildStrips();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            _timer.Tick += OnTick;
            _timer.Start();

            // Disk space, CPU temperature and Windows Update (1769-1771)
            _sources = new AlertSources(Center);
            _sources.Start();

            // A pinned panel is open from the start.
            if (_options.Pinned) Open(manual: true);
        }

        private void End()
        {
            _timer.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _sources?.Stop();
            Center.ToastRequested -= OnToast;
            _panel?.Close();
            _panel = null;
            CloseStrips();
        }

        private void BuildStrips()
        {
            if (_shell == null) return;
            List<AppBarScreen> screens = AppBarScreen.FromAllScreens();
            var all = screens.Select(s => s.Bounds).ToList();
            foreach (AppBarScreen s in screens.Where(s => ScreenEdges.RightEdgeIsFree(s.Bounds, all)))
            {
                try
                {
                    var strip = new EdgeStrip(_shell.AppBarManager, _shell.ExplorerHelper, _shell.FullScreenHelper, s);
                    strip.Show();
                    _strips.Add(strip);
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: no strip on " + s.DeviceName + ": " + ex.Message); }
            }
            _current = _strips.FirstOrDefault(x => x.Screen.Primary) ?? _strips.FirstOrDefault();
            if (_options.Pinned) _current?.SetReservedWidth(PanelWindow.PanelWidthDip);
        }

        private void CloseStrips()
        {
            foreach (EdgeStrip strip in _strips)
            {
                try { strip.CloseStrip(); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: closing a strip: " + ex.Message); }
            }
            _strips.Clear();
            _current = null;
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // Screens came, went or moved: every strip is made again, and a pinned panel follows its strip.
            _panel?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_panel == null) return;
                CloseStrips();
                BuildStrips();
                if (_panel.IsShown && _current != null) _panel.MoveTo(TargetFor(_current));
            }), DispatcherPriority.Background);
        }

        /// <summary>The pin widens the strip to the panel (programs end at the panel, 1796A), unpinning narrows it.</summary>
        private void OnPinChanged()
        {
            if (_current == null) return;
            _current.SetReservedWidth(_options.Pinned ? PanelWindow.PanelWidthDip : EdgeStrip.StripWidthDip);
            _panel.Dispatcher.BeginInvoke(new Action(() => { if (_panel != null && _current != null) _panel.MoveTo(TargetFor(_current)); }),
                DispatcherPriority.Background);
        }

        /// <summary>The panel's rectangle on a strip's screen: against the screen edge, between the menu bar and RodaBar.</summary>
        private static System.Drawing.Rectangle TargetFor(EdgeStrip strip)
        {
            System.Drawing.Rectangle wa = strip.WorkArea;
            System.Drawing.Rectangle r = strip.Bounds;
            int w = (int)Math.Round(PanelWindow.PanelWidthDip * (strip.DpiScale > 0 ? strip.DpiScale : 1));
            return new System.Drawing.Rectangle(r.Right - w, wa.Top, w, wa.Height);
        }

        private void SlideInHere()
        {
            if (_current != null) _panel.SlideIn(TargetFor(_current));
            else _panel.SlideIn();
        }

        /// <summary>Called by the host application when full-screen programs start or stop (ManagedShell's
        /// FullScreenHelper), with their windows in device pixels. Any of them turns do not disturb on (alerts wait);
        /// the panel is kept shut only on a screen that has one.</summary>
        public void SetFullscreen(IEnumerable<System.Drawing.Rectangle> windows)
        {
            _fullscreenWindows = windows?.ToList() ?? new List<System.Drawing.Rectangle>();
            Center.SetFullscreen(_fullscreenWindows.Count > 0);
            if (_panel != null && _panel.IsShown && !_options.Pinned && FullscreenOn(_current)) Close();
        }

        /// <summary>A full-screen program on the screen of this strip (no strips: the primary screen).</summary>
        private bool FullscreenOn(EdgeStrip strip)
        {
            if (_fullscreenWindows.Count == 0) return false;
            System.Drawing.Rectangle screen = strip != null ? Screen.FromRectangle(strip.Bounds).Bounds : Screen.PrimaryScreen.Bounds;
            return ScreenEdges.HasFullscreenProgram(screen, _fullscreenWindows);
        }

        // For the control channel (1804A): drive the panel without the pointer, and read its state.
        public bool PanelShown => _panel != null && _panel.IsShown;
        public bool Pinned => _options.Pinned;
        public IReadOnlyList<System.Drawing.Rectangle> FullscreenWindows => _fullscreenWindows;
        public System.Drawing.Rectangle? PanelBounds => PanelShown ? _panel.OpenBounds : (System.Drawing.Rectangle?)null;

        public void OpenPanel()
        {
            if (_panel != null && !_panel.IsShown) Open(manual: true);
        }

        public void ClosePanel()
        {
            if (_panel != null && _panel.IsShown) Close();
        }

        /// <summary>Pinning opens the panel; unpinning leaves it open until the pointer has been away a moment.</summary>
        public void SetPinned(bool pinned)
        {
            if (_panel == null) return;
            if (pinned) OpenPanel();
            _panel.SetPinned(pinned);
        }

        /// <summary>The menu-bar button: opens the panel, or closes it.</summary>
        public void Toggle()
        {
            if (_panel == null) return;
            if (_panel.IsShown) Close(); else Open(manual: true);
        }

        private void Open(bool manual)
        {
            if (manual) _trigger.OpenManually(DateTime.Now);
            SlideInHere();
        }

        private void Close()
        {
            _trigger.CloseManually();
            _panel.SlideOut();
        }

        private void OnToast(Alert alert)
        {
            try { new ToastWindow(alert).ShowToast(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: toast failed: " + ex.Message); }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_panel == null) return;

            // Expired alerts go to the history about once a second.
            if (++_tick % 10 == 0) Center.ExpireOld();

            System.Drawing.Point p = Cursor.Position;
            bool nearEdge;
            if (_strips.Count > 0)
            {
                // In a strip, between the menu bar and RodaBar. A closed panel follows the pointer to another
                // screen's strip; an open or pinned one stays where it is (one panel at a time, 1797A).
                EdgeStrip hit = _strips.FirstOrDefault(s => InStrip(s, p));
                if (hit != null && hit != _current && !_panel.IsShown && !_options.Pinned) _current = hit;
                nearEdge = hit != null && hit == _current;

                // A pinned panel follows changes of its work area (the menu bar or RodaBar resized), about once a second.
                if (_tick % 10 == 0 && _panel.IsShown && _current != null) _panel.MoveTo(TargetFor(_current));
            }
            else
            {
                Screen primary = Screen.PrimaryScreen;
                System.Drawing.Rectangle wa = primary.WorkingArea;
                nearEdge = p.X >= primary.Bounds.Right - 2 && p.Y >= wa.Top && p.Y < wa.Bottom;
            }
            bool overPanel = _panel.IsShown && _panel.OpenBounds.Contains(p);
            // a full-screen program keeps the panel shut on its own screen only
            bool suppressed = FullscreenOn(_strips.Count > 0 ? _current : null) || (Control.MouseButtons != MouseButtons.None && !_objectDrag);

            EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
            if (a == EdgeAction.Open) SlideInHere();
            else if (a == EdgeAction.Close) _panel.SlideOut();
        }

        private static bool InStrip(EdgeStrip s, System.Drawing.Point p)
        {
            System.Drawing.Rectangle r = s.Bounds;
            if (p.X < r.Left || p.X >= r.Right || p.Y < r.Top || p.Y >= r.Bottom) return false;
            System.Drawing.Rectangle wa = s.WorkArea;
            return p.Y >= wa.Top && p.Y < wa.Bottom;
        }
    }
}
