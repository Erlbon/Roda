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
    public sealed partial class ActionCentreHost
    {
        private static ActionCentreHost _instance;

        /// <summary>Null until Start. Sources (disk, CPU, Windows Update) post their alerts here.</summary>
        public static ActionCentreHost Instance => _instance;

        public AlertCenter Center { get; } = new AlertCenter();

        private readonly IActionCentreOptions _options;
        private readonly EdgeTrigger _trigger = new EdgeTrigger();
        // 2690A (11 Dec 2026): the 100 ms edge check runs only while it has work (EdgePolling): the pointer is in a strip
        // (the strip's mouse-enter starts it) or an unpinned panel is open. The slow jobs run on the 1 s timer.
        private readonly DispatcherTimer _edgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly DispatcherTimer _slowTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private PanelWindow _panel;
        private AlertSources _sources;

        private readonly Action<string> _runCommand;
        private readonly Func<BarObject, UIElement> _createObject;
        private bool _objectDrag;

        // The reserved strips (1795A): one per screen with a free right edge (1797A). Without a ShellManager (the
        // preview rig) there are none, and the last 2 pixels of the primary screen open the panel as before.
        // Shared with the app bar (EdgeStripSet, 6 Dec 2026).
        private readonly EdgeStripSet _edges;

        // Where the full-screen programs are (device pixels): the panel stays shut only on their screens.
        private List<System.Drawing.Rectangle> _fullscreenWindows = new List<System.Drawing.Rectangle>();

        /// <summary>Where the five objects sit now (1761).</summary>
        public Placements Placements { get; private set; }

        /// <summary>Raised after an object moved, from the panel, the menu bar or the settings page.</summary>
        public event EventHandler PlacementsChanged;

        private readonly EventHandler _onOptionsPlacementsChanged;

        private ActionCentreHost(IActionCentreOptions options, Action<string> runCommand, Func<BarObject, UIElement> createObject, ShellManager shell)
        {
            _options = options;
            _edges = new EdgeStripSet(shell, PanelSide.Right, "Action centre");
            _runCommand = runCommand;
            _createObject = createObject;
            Placements = Placements.Parse(options.Placements);
            _onOptionsPlacementsChanged = (s, e) =>
            {
                Placements fresh = Placements.Parse(_options.Placements);
                if (fresh.ToString() == Placements.ToString()) return;   // our own save coming back
                Placements = fresh;
                PlacementsChanged?.Invoke(this, EventArgs.Empty);
            };
            _options.PlacementsChanged += _onOptionsPlacementsChanged;
        }

        /// <summary>The live control for an object in the panel (null = the stand-in).</summary>
        internal UIElement CreateObject(BarObject o) => _createObject?.Invoke(o);

        /// <summary>Moves an object between the bars (1765). Saves the place; both bars rebuild from the saved text.</summary>
        public void MoveObject(BarObject o, BarPlace place)
        {
#if !RODAPE
            // 2615A (10 Dec 2026): the menu bar's head is 380 DIP and never grows; a move to the bar that does not fit is
            // refused and the item stays where it is
            if (place == BarPlace.MenuBar && Placements.Get(o) != BarPlace.MenuBar && Roda.Common.StatusColumn.HeadUsedWidth != null
                && !Roda.Common.StatusColumn.HeadHasRoom(Roda.Common.StatusColumn.HeadUsedWidth()))
            {
                // after the drag or the menu that asked has finished
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                    Roda.Common.RodaMessage.Show(Roda.Common.StatusColumn.NoRoomMessage, "Menu bar", System.Windows.MessageBoxButton.OK, Roda.Common.RodaMessageImage.Information)));
                return;
            }
#endif
            if (!Placements.Move(o, place)) return;
            _options.Placements = Placements.ToString();   // the settings change makes the menu bar rebuild
            PlacementsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Do not disturb by hand (1763), from the panel's button or the menu bar's (2553A). Saved; the alert
        /// store's change redraws both buttons.</summary>
        public void SetDoNotDisturb(bool on)
        {
            _options.DoNotDisturb = on;
            Center.SetManualDnd(on);
        }

        /// <summary>Runs a Roda command by identifier (2553A: the menu bar's light/dark button, "SwitchLightDark").</summary>
        public void RunCommand(string id) => _runCommand?.Invoke(id);

        /// <summary>Raised after Start (2553A): a menu bar button made before the host follows its alert store from then on.</summary>
        public static event EventHandler Started;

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
            Started?.Invoke(host, EventArgs.Empty);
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
            _edges.StripEntered += OnStripEntered;
            BuildStrips();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            ScreenRoles.Changed += OnDisplaySettingsChanged;   // 7 Dec 2026, 1964B
            _edgeTimer.Tick += OnTick;
            _slowTimer.Tick += OnSlowTick;
            _slowTimer.Start();
            if (!_edges.Any) _edgeTimer.Start();   // no strips (the preview rig): the old check, all the time

            // Disk space, CPU temperature and Windows Update (1769-1771)
            _sources = new AlertSources(Center);
            _sources.Start();

            // Timers, stopwatch, alarms and the time-sync check (1914A, 1921B, 1922A; 6 Dec 2026)
            StartClock();

            // A pinned panel is open from the start.
            if (_options.Pinned) Open(manual: true);
        }

        private void End()
        {
            _edgeTimer.Stop();
            _slowTimer.Stop();
            _options.PlacementsChanged -= _onOptionsPlacementsChanged;
            if (_options is IDisposable disp) disp.Dispose();
            _edges.StripEntered -= OnStripEntered;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            ScreenRoles.Changed -= OnDisplaySettingsChanged;
            _sources?.Stop();
            StopClock();
            Center.ToastRequested -= OnToast;
            _panel?.ClearGrabs();
            _panel?.Close();
            _panel = null;
            CloseStrips();
        }

        private void BuildStrips() => _edges.Build(_options.Pinned, PanelWindow.PanelWidthDip);

        private void CloseStrips() => _edges.Close();


        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // Screens came, went or moved: every strip is made again, and a pinned panel follows its strip.
            _panel?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_panel == null) return;
                CloseStrips();
                BuildStrips();
                if (_panel.IsShown && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current));
            }), DispatcherPriority.Background);
        }

        /// <summary>The pin widens the strip to the panel (programs end at the panel, 1796A), unpinning narrows it.</summary>
        private void OnPinChanged()
        {
            if (_edges.Current == null) return;
            _edges.SetPinned(_options.Pinned, PanelWindow.PanelWidthDip);
            _panel.Dispatcher.BeginInvoke(new Action(() => { if (_panel != null && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current)); }),
                DispatcherPriority.Background);
        }

        /// <summary>The panel's rectangle on a strip's screen: against the screen edge, between the menu bar and RodaBar.</summary>
        private static System.Drawing.Rectangle TargetFor(EdgeStrip strip) => EdgeStripSet.TargetFor(strip, PanelWindow.PanelWidthDip);

        private void SlideInHere()
        {
            if (_edges.Current != null) _panel.SlideIn(TargetFor(_edges.Current));
            else _panel.SlideIn();
        }

        /// <summary>Called by the host application when full-screen programs start or stop (ManagedShell's
        /// FullScreenHelper), with their windows in device pixels. Any of them turns do not disturb on (alerts wait);
        /// the panel is kept shut only on a screen that has one.</summary>
        public void SetFullscreen(IEnumerable<System.Drawing.Rectangle> windows)
        {
            _fullscreenWindows = windows?.ToList() ?? new List<System.Drawing.Rectangle>();
            Center.SetFullscreen(_fullscreenWindows.Count > 0);
            if (_panel == null) return;
            bool here = FullscreenOn(_edges.Current);
            if (_panel.IsShown && !_options.Pinned && here) { Close(); return; }
            // Roda change (9 Dec 2026, status panel over fullscreen): a pinned panel gets out of the way too, and
            // comes back when the full-screen program leaves the front (mstsc, games, videos)
            switch (_yield.Update(_options.Pinned, _panel.IsShown, here))
            {
                case YieldAction.Hide: Close(); break;
                case YieldAction.Return: Open(manual: true); break;
            }
        }

        private readonly FullscreenYield _yield = new FullscreenYield();

        /// <summary>A full-screen program on the screen of this strip (no strips: the primary screen).</summary>
        private bool FullscreenOn(EdgeStrip strip) => EdgeStripSet.FullscreenOn(strip, _fullscreenWindows);

        // For the control channel (1804A): drive the panel without the pointer, and read its state.
        public bool PanelShown => _panel != null && _panel.IsShown;
        public bool Pinned => _options.Pinned;
        public IReadOnlyList<System.Drawing.Rectangle> FullscreenWindows => _fullscreenWindows;
        public System.Drawing.Rectangle? PanelBounds => PanelShown ? _panel.OpenBounds : (System.Drawing.Rectangle?)null;

        /// <summary>
        /// Roda addition (9 Dec 2026): a copied screen grab goes into the panel instead of the corner picture, but only
        /// while the panel is pinned open on the screen the grab was taken on (<paramref name="at"/>, device pixels) and
        /// no fullscreen program is in front there. Returns false when it was not taken: the grabber shows its corner
        /// picture and keeps the picture's copy. Call on the UI thread.
        /// </summary>
        public bool PostGrab(PanelGrab grab, System.Drawing.Point at)
        {
            if (_panel == null || grab == null) return false;
            System.Drawing.Rectangle screen = Screen.FromPoint(at).Bounds;
            bool fullscreen = FullscreenOn(_edges.Any ? _edges.Current : null);
            if (!PanelGrabRules.GoesToPanel(_panel.IsShown, _options.Pinned, fullscreen, _panel.OpenBounds, screen)) return false;
            _panel.AddGrab(grab);
            return true;
        }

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
            if (!pinned) StartEdgeCheck();   // an unpinned panel stays open until the pointer has been away a moment
        }

        /// <summary>The pointer came into a strip: start the fast check (2690A).</summary>
        private void OnStripEntered(EdgeStrip strip) => StartEdgeCheck();

        private void StartEdgeCheck()
        {
            if (_panel != null && !_edgeTimer.IsEnabled) _edgeTimer.Start();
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
            StartEdgeCheck();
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

        /// <summary>Once a second (2690A): the slow jobs that used to ride on the 100 ms tick, and a safety net for the
        /// edge check (a mouse-enter that was missed, strips that came or went).</summary>
        private void OnSlowTick(object sender, EventArgs e)
        {
            if (_panel == null) return;

            Center.ExpireOld();   // expired alerts go to the history
            PollClock();          // timers, alarms, the day's task alert

            // A panel follows changes of its work area (the menu bar or RodaBar resized).
            if (_edges.Any && _panel.IsShown && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current));

            if (!_edgeTimer.IsEnabled
                && EdgePolling.NeedsFast(_edges.Any, _panel.IsShown, _options.Pinned, !_panel.IsShown && _edges.Hit(Cursor.Position) != null))
                _edgeTimer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_panel == null) return;

            System.Drawing.Point p = Cursor.Position;
            bool nearEdge;
            if (_edges.Any)
            {
                // In a strip, between the menu bar and RodaBar. A closed panel follows the pointer to another
                // screen's strip; an open or pinned one stays where it is (one panel at a time, 1797A).
                EdgeStrip hit = _edges.Hit(p);
                if (hit != null && hit != _edges.Current && !_panel.IsShown && !_options.Pinned) _edges.Current = hit;
                nearEdge = hit != null && hit == _edges.Current;
            }
            else
            {
                Screen primary = Screen.PrimaryScreen;
                nearEdge = EdgeGeometry.AtScreenEdge(PanelSide.Right, primary.Bounds, primary.WorkingArea, p);
            }
            // 2551A (9 Dec 2026): while a task is being typed the panel stays, wherever the pointer drifts
            bool overPanel = _panel.IsShown && (_panel.OpenBounds.Contains(p) || _panel.IsTyping);
            // a full-screen program keeps the panel shut on its own screen only
            bool suppressed = FullscreenOn(_edges.Any ? _edges.Current : null) || (Control.MouseButtons != MouseButtons.None && !_objectDrag);

            EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
            if (a == EdgeAction.Open) SlideInHere();
            else if (a == EdgeAction.Close) _panel.SlideOut();

            // nothing left to watch: the pointer is away and the panel is shut (or pinned open)
            if (EdgePolling.CanStop(_edges.Any, _panel.IsShown, _options.Pinned, _trigger.IsOpen, nearEdge)) _edgeTimer.Stop();
        }
    }
}
