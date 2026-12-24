using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using ManagedShell;
using Microsoft.Win32;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Runs the app bar (1798A-1800A, 1816A-1821A): a reserved strip at the left edge of every screen (1799A), one
    /// panel that opens on the screen the pointer rests on (as 1797A), the pin that keeps its width free (1796A),
    /// and the list of pinned and open programs. The same edge mechanism as the action centre (EdgeStripSet,
    /// EdgeTrigger). Start and Stop on the UI thread; one per Roda process.
    /// </summary>
    public sealed class AppBarHost
    {
        private static AppBarHost _instance;

        /// <summary>Null until Start (or after Stop).</summary>
        public static AppBarHost Instance => _instance;

        private readonly IAppBarOptions _options;
        private readonly IAppBarPrograms _programs;
        private readonly EdgeStripSet _edges;
        private readonly EdgeTrigger _trigger = new EdgeTrigger();
        // 2690A (11 Dec 2026): as in ActionCentreHost, the 100 ms edge check runs only while it has work (EdgePolling),
        // and the slow jobs (the foreground note, the list while the fast check is off, the panel's place) run once a second.
        private readonly DispatcherTimer _edgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly DispatcherTimer _slowTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly WindowWatcher _windows;
        private AppBarPanel _panel;
        private readonly PanelSide _side;
        private int _tick;
        private bool _listDirty = true;
        private List<System.Drawing.Rectangle> _fullscreenWindows = new List<System.Drawing.Rectangle>();
        private List<ProgramLine> _lines = new List<ProgramLine>();

        private AppBarHost(IAppBarOptions options, IAppBarPrograms programs, ShellManager shell)
        {
            _options = options;
            _programs = programs;
            _windows = new WindowWatcher(shell);
            // a file dragged onto a strip opens the app bar there, so it can be dropped to pin it (1820A)
            // the program panel takes the edge the status panel leaves: the left one, or the right one when swapped
            _side = Roda.Common.StatusColumn.OnLeft ? PanelSide.Right : PanelSide.Left;
            _edges = new EdgeStripSet(shell, _side, "App bar", strip =>
            {
                strip.OpenOnDrag(OpenOnStrip);
                strip.ShowHandle(OpenOnStrip, Roda.Common.Localization.DisplayString.Translate("Open the program panel"));
            });
        }

        /// <param name="shell">Roda's ShellManager: the strips are app bars through it, and its window list feeds the
        /// open programs. Null = no strips (the preview rig): the left 2 pixels of the primary screen open it.</param>
        public static AppBarHost Start(IAppBarOptions options, IAppBarPrograms programs, ShellManager shell = null)
        {
            if (_instance != null) return _instance;
            var host = new AppBarHost(options, programs, shell);
            _instance = host;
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
            _panel = new AppBarPanel(_options, _programs, line => AppBarLines.PickWindow(line, _windows.LastUsed), _side);
            _panel.PinChanged += OnPinChanged;
            _panel.WidthChanged += OnWidthChanged;
            _programs.PinnedChanged += OnPinnedChanged;
            _windows.IconsArrived += MarkDirty;
            _edges.StripEntered += OnStripEntered;
            _edges.Build(_options.Pinned, _panel.WidthDip);
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            ScreenRoles.Changed += OnDisplaySettingsChanged;   // 7 Dec 2026, 1964B
            _edgeTimer.Tick += OnTick;
            _slowTimer.Tick += OnSlowTick;
            _slowTimer.Start();
            if (!_edges.Any) _edgeTimer.Start();   // no strips (the preview rig): the old check, all the time
            // 1845B, 2195A: the list follows the desktop you are on
            _desktops = Roda.VirtualDesktops.DesktopService.Start();
            _desktops.Changed += OnDesktopsChanged;
            _panel.AllDesktopsChanged += OnDesktopsChanged;
            Roda.Interop.DockedWindows.Listed = () => AndroidRooms.Current?.DockedWindows ?? Array.Empty<IntPtr>();
            Roda.Interop.DockedWindows.Show = ShowDocked;
            if (_options.Pinned) Open(manual: true);
        }

        /// <summary>A press on a docked Android app's button (2664C): the panel opens on the app (4241A: it was hidden with the panel).</summary>
        private bool ShowDocked(IntPtr window)
        {
            if (_panel == null || !_panel.ShowDocked(window)) return false;
            if (_panel.IsShown) _trigger.OpenManually(DateTime.Now);   // the pointer left the panel for the bar: it must not close under the press
            else Open(manual: true);
            return true;
        }

        private Roda.VirtualDesktops.DesktopService _desktops;

        private void OnDesktopsChanged(object sender, EventArgs e)
        {
            _listDirty = true;
            if (_panel != null && _panel.IsShown) RefreshList();
        }

        private void End()
        {
            _edgeTimer.Stop();
            _slowTimer.Stop();
            _edges.StripEntered -= OnStripEntered;
            if (_desktops != null) _desktops.Changed -= OnDesktopsChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            ScreenRoles.Changed -= OnDisplaySettingsChanged;
            _programs.PinnedChanged -= OnPinnedChanged;
            _windows.IconsArrived -= MarkDirty;
            _panel?.Close();
            _panel = null;
            _edges.Close();
        }

        private void MarkDirty() => _listDirty = true;


        private void OnPinnedChanged(object sender, EventArgs e) =>
            _panel?.Dispatcher.BeginInvoke(new Action(() => { _listDirty = true; RefreshList(); }), DispatcherPriority.Background);

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // Screens came, went or moved: every strip is made again, and a pinned app bar follows its strip.
            _panel?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_panel == null) return;
                _edges.Close();
                _edges.Build(_options.Pinned, _panel.WidthDip);
                if (_panel.IsShown && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current));
            }), DispatcherPriority.Background);
        }

        private void OnPinChanged()
        {
            if (_edges.Current == null) return;
            _edges.SetPinned(_options.Pinned, _panel.WidthDip);
            _panel.Dispatcher.BeginInvoke(new Action(() => { if (_panel != null && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current)); }),
                DispatcherPriority.Background);
        }

        private System.Drawing.Rectangle TargetFor(EdgeStrip strip) => EdgeStripSet.TargetFor(strip, _panel?.WidthDip ?? AppBarPanel.PanelWidthDip);

        /// <summary>2665A: the panel widened (the phone's screen docked) or narrowed again. It keeps its new width's
        /// space while pinned, and moves to its new place when open.</summary>
        private void OnWidthChanged()
        {
            if (_panel == null) return;
            if (_options.Pinned && _edges.Current != null) _edges.SetPinned(true, _panel.WidthDip);
            if (!_panel.IsShown) return;
            if (_edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current));
            else
            {
                // no strips (the preview rig): the primary screen's left edge
                System.Drawing.Rectangle wa = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                double scale = System.Windows.Media.VisualTreeHelper.GetDpi(_panel).DpiScaleX;
                int w = (int)Math.Round(_panel.WidthDip * scale);
                _panel.MoveTo(new System.Drawing.Rectangle(_side == PanelSide.Right ? wa.Right - w : wa.Left, wa.Top, w, wa.Height));
            }
        }

        /// <summary>Called by the host application when full-screen programs start or stop: the app bar stays shut on
        /// a screen that has one (as the action centre).</summary>
        public void SetFullscreen(IEnumerable<System.Drawing.Rectangle> windows)
        {
            _fullscreenWindows = windows?.ToList() ?? new List<System.Drawing.Rectangle>();
            if (_panel == null) return;
            bool here = EdgeStripSet.FullscreenOn(_edges.Current, _fullscreenWindows);
            if (_panel.IsShown && !_options.Pinned && here) { Close(); return; }
            // Roda change (9 Dec 2026, status panel over fullscreen): a pinned program panel gets out of the way too,
            // and comes back when the full-screen program leaves the front
            switch (_yield.Update(_options.Pinned, _panel.IsShown, here))
            {
                case YieldAction.Hide: Close(); break;
                case YieldAction.Return: Open(manual: true); break;
            }
        }

        private readonly FullscreenYield _yield = new FullscreenYield();

        // For the control channel (1804A).
        public bool PanelShown => _panel != null && _panel.IsShown;
        public bool Pinned => _options.Pinned;
        public System.Drawing.Rectangle? PanelBounds => PanelShown ? _panel.OpenBounds : (System.Drawing.Rectangle?)null;
        public IReadOnlyList<System.Drawing.Rectangle> Strips => _edges.Strips.Select(s => s.Bounds).ToList();

        /// <summary>The lines as shown: name, pinned, and the number of windows.</summary>
        public IReadOnlyList<ProgramLine> Lines => _lines;

        public void OpenPanel()
        {
            if (_panel != null && !_panel.IsShown) Open(manual: true);
        }

        /// <summary>Opens the panel on a room (2744A: "Use Pixel 8 in Roda?" Yes shows the Phone room).</summary>
        public void OpenRoom(string room)
        {
            if (_panel == null) return;
            _panel.ShowRoom(room);
            OpenPanel();
        }

        public void ClosePanel()
        {
            if (_panel != null && _panel.IsShown) Close();
        }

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

        private void OpenOnStrip(EdgeStrip strip)
        {
            if (_panel == null || _panel.IsShown) return;
            if (!_options.Pinned) _edges.Current = strip;
            Open(manual: true);
        }

        private void Open(bool manual)
        {
            if (manual) _trigger.OpenManually(DateTime.Now);
            _windows.NoteForeground();   // the window in front before the panel came (it is no longer noted ten times a second)
            _listDirty = true;
            RefreshList();
            StartEdgeCheck();
            if (_edges.Current != null) _panel.SlideIn(TargetFor(_edges.Current));
            else _panel.SlideIn();
        }

        private void Close()
        {
            _trigger.CloseManually();
            _panel.SlideOut();
        }

        /// <summary>Reads the windows and the pins and hands the lines to the panel (it redraws only on a change).</summary>
        private void RefreshList()
        {
            if (_panel == null) return;
            try
            {
                List<OpenWindow> windows = _windows.Read();
                bool many = _desktops != null && _desktops.Desktops.Count > 1;
                windows = AppBarLines.OnDesktop(windows, _desktops?.Current?.Id, _options.AllDesktops || !many);
                _lines = AppBarLines.Build(_programs.Pinned, windows);
                _panel.SetLines(_lines, _windows.Foreground);
                _listDirty = false;
            }
            catch (Exception ex) { ShellLogger.Warning("App bar: reading the programs: " + ex.Message); }
        }

        /// <summary>Once a second (2690A): the foreground note, the list and the panel's place when the fast check is
        /// off (a pinned panel), and a safety net for the edge check (a mouse-enter that was missed).</summary>
        private void OnSlowTick(object sender, EventArgs e)
        {
            if (_panel == null) return;
            _windows.NoteForeground();

            if (_panel.IsShown)
            {
                // the list follows windows opening, closing and changing titles; the panel follows its work area
                if (!_edgeTimer.IsEnabled) RefreshList();
                if (_edges.Any && _edges.Current != null) _panel.MoveTo(TargetFor(_edges.Current));
            }

            if (!_edgeTimer.IsEnabled
                && EdgePolling.NeedsFast(_edges.Any, _panel.IsShown, _options.Pinned, !_panel.IsShown && _edges.Hit(Cursor.Position) != null))
                _edgeTimer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_panel == null) return;
            _tick++;

            // While shown, the list follows windows opening, closing and changing titles (twice a second).
            if (_panel.IsShown && (_listDirty || _tick % 5 == 0)) RefreshList();

            System.Drawing.Point p = Cursor.Position;
            bool nearEdge;
            if (_edges.Any)
            {
                // A closed app bar follows the pointer to another screen's strip; an open or pinned one stays (1797A).
                EdgeStrip hit = _edges.Hit(p);
                if (hit != null && hit != _edges.Current && !_panel.IsShown && !_options.Pinned) _edges.Current = hit;
                nearEdge = hit != null && hit == _edges.Current;
            }
            else
            {
                Screen primary = Screen.PrimaryScreen;
                nearEdge = EdgeGeometry.AtScreenEdge(_side, primary.Bounds, primary.WorkingArea, p);
            }

            // Over the panel, or its right-click menu is open (the menu may reach beyond the panel).
            bool overPanel = _panel.IsShown && (_panel.OpenBounds.Contains(p) || _panel.MenuOpen);
            bool suppressed = EdgeStripSet.FullscreenOn(_edges.Any ? _edges.Current : null, _fullscreenWindows)
                              || Control.MouseButtons != MouseButtons.None;

            EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
            if (a == EdgeAction.Open) Open(manual: false);
            else if (a == EdgeAction.Close) _panel.SlideOut();

            // nothing left to watch: the pointer is away and the panel is shut (or pinned open)
            if (EdgePolling.CanStop(_edges.Any, _panel.IsShown, _options.Pinned, _trigger.IsOpen, nearEdge)) _edgeTimer.Stop();
        }
    }
}
