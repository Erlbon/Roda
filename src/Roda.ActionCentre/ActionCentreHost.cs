using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using ManagedShell;
using ManagedShell.AppBar;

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

        /// <summary>Installs a recommended program by winget ID through Spoke-Capio (wired in Program.cs for desktop builds).</summary>
        public static Func<string, System.Threading.Tasks.Task<bool>> InstallRecommendedProgram;

        /// <summary>Resolves the installed path of Spoke-Ego's ego-daemon.exe (wired in Program.cs via SpokeManager).</summary>
        public static Func<string> ResolveEgoDaemonPath;

        public AlertCenter Center { get; } = new AlertCenter();

        private readonly IActionCentreOptions _options;
        // 2788B, 2795B (12 Dec 2026): the rail is always on screen and the menu bar's arrow opens and closes the panel.
        // The pointer at the edge opens it too (below, back since 16 Dec 2026). The slow jobs run on the 1 s timer.
#if !RODAPE
        private readonly ScreenSleepWarning _sleepWarning = new ScreenSleepWarning();
#endif

        // 16 Dec 2026 (the owner: "please re-enable"): the hot edge is back. The pointer resting at the screen's right edge
        // opens the panel, and a panel the edge opened closes when the pointer has left. A panel opened by the arrow or
        // the pin stays until closed, as 2795B decided. The 100 ms check runs only while it has work: the pointer is over
        // the rail, or an edge-opened panel is open.
        private readonly EdgeTrigger _trigger = new EdgeTrigger();
        private readonly DispatcherTimer _edgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private bool _openedByEdge;
        private const double HotEdgeDip = 6;
        private PanelWindow _panel;
        private AlertSources _sources;
        private WindowsToastAlerts _toasts;

        private readonly Action<string> _runCommand;
        private readonly Func<BarObject, UIElement> _createObject;

        // The reserved strips (1795A): one per screen with a free right edge (1797A), as wide as the rail (2789C), so
        // maximised windows end at it. Without a ShellManager (the preview rig) there are none and the rail sits on the
        // primary screen. Shared with the app bar (EdgeStripSet, 6 Dec 2026).
        private readonly EdgeStripSet _edges;

        // The edge the panel stands on: the right one, or the left one when the sides are swapped. Fixed for this host;
        // a change of side starts a new one.
        private readonly PanelSide _side;

        // Where the full-screen programs are (device pixels): the panel stays shut only on their screens.
        private List<System.Drawing.Rectangle> _fullscreenWindows = new List<System.Drawing.Rectangle>();

        /// <summary>Where the five objects sit now (1761).</summary>
        public Placements Placements { get; private set; }

        /// <summary>Raised after an object moved, from the panel, the menu bar or the settings page, and when the menu bar
        /// gains or loses room for one.</summary>
        public event EventHandler PlacementsChanged;

        /// <summary>Objects placed on the menu bar that it has no room for now: the rail shows them until it has.</summary>
        public IReadOnlyCollection<BarObject> NoRoomOnBar => _noRoomOnBar;
        private HashSet<BarObject> _noRoomOnBar = new HashSet<BarObject>();

        public void SetNoRoomOnBar(IEnumerable<BarObject> objects)
        {
            var fresh = new HashSet<BarObject>(objects);
            if (fresh.SetEquals(_noRoomOnBar)) return;
            _noRoomOnBar = fresh;
            PlacementsChanged?.Invoke(this, EventArgs.Empty);
        }

        private readonly EventHandler _onOptionsPlacementsChanged;

        private ActionCentreHost(IActionCentreOptions options, Action<string> runCommand, Func<BarObject, UIElement> createObject, ShellManager shell)
        {
            _options = options;
            _side = Roda.Common.StatusColumn.OnLeft ? PanelSide.Left : PanelSide.Right;
            _edges = new EdgeStripSet(shell, _side, "Action centre", restWidthDip: Roda.Common.StatusColumn.RailWidth, panelScreenOnly: true);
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
        public void MoveObject(BarObject o, BarPlace place) => MoveObject(o, place, reorder: false, before: null);

        /// <summary>Drops an object into the rail just before <paramref name="before"/> (last when null), from the rail
        /// itself or from the menu bar (13 Dec 2026, reordering in the rail).</summary>
        public void MoveObjectBefore(BarObject o, BarObject? before) => MoveObject(o, BarPlace.Panel, reorder: true, before: before);

        private void MoveObject(BarObject o, BarPlace place, bool reorder, BarObject? before)
        {
#if !RODAPE
            // 2615A (10 Dec 2026): the menu bar's head is 380 DIP at most; a move to the bar that does not fit is
            // refused and the item stays where it is
            if (place == BarPlace.MenuBar && Placements.Get(o) != BarPlace.MenuBar && Roda.Common.StatusColumn.HeadUsedWidth != null
                && !Roda.Common.StatusColumn.HeadHasRoom(Roda.Common.StatusColumn.HeadUsedWidth(),
                    room: Roda.Common.StatusColumn.HeadRoom?.Invoke() ?? Roda.Common.StatusColumn.HeadWidth))
            {
                // after the drag or the menu that asked has finished
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                    Roda.Common.RodaMessage.Show(Roda.Common.StatusColumn.NoRoomMessage, "Menu bar", System.Windows.MessageBoxButton.OK, Roda.Common.RodaMessageImage.Information)));
                return;
            }
#endif
            bool moved = Placements.Move(o, place);
            bool reordered = reorder && Placements.MoveBefore(o, before);
            if (!moved && !reordered) return;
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

        /// <summary>
        /// 3055A (14 Dec 2026): the Presenting switch. Presenting is on when the switch is on or Windows reports a
        /// presentation; neither turns the other off. Not saved: it is off again at the next start.
        /// </summary>
        public bool PresentingByHand { get; private set; }
        public bool PresentingByWindows { get; private set; }

        public void SetPresenting(bool byHand)
        {
            PresentingByHand = byHand;
            Center.SetPresenting(PresentingByHand || PresentingByWindows);
        }

        /// <summary>The rail's bell (16 Dec 2026): the level picked in its menu. Presenting is the stricter level, so Do not
        /// disturb by hand goes off when Presenting goes on; Full and Quiet Alert are the two ways of being off both.</summary>
        public void ChooseLevel(StateLevel level)
        {
            switch (level)
            {
                case StateLevel.DoNotDisturb: SetPresenting(false); SetDoNotDisturb(true); break;
                case StateLevel.Presenting: SetDoNotDisturb(false); SetPresenting(true); break;
                default:
                    _options.FullAlert = level == StateLevel.FullAlert;
                    Center.SetFullAlert(_options.FullAlert);
                    SetDoNotDisturb(false);
                    SetPresenting(false);
                    break;
            }
        }

        /// <summary>Runs a Roda command by identifier (2553A: the menu bar's light/dark button, "SwitchLightDark").</summary>
        public void RunCommand(string id) => _runCommand?.Invoke(id);

        /// <summary>Once a second, for the bars' times.</summary>
        public event Action SecondPassed;

        /// <summary>4341A: the date and time for the menu bar of a screen without the panel, with the panel's own menus.</summary>
        public ClockPlate TimeForOtherBar() => new ClockPlate(_panel, _options, onOtherBar: true);

        /// <summary>Raised after Start (2553A): a menu bar button made before the host follows its alert store from then on.</summary>
        public static event EventHandler Started;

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
            Center.SetFullAlert(_options.FullAlert);
            // 2837: before Program posts "Roda started again after an error", which then sits above them
            Center.PersistErrorAlerts(System.IO.Path.Combine(Roda.Common.RodaPaths.DataFolder, "error-alerts.json"),
                () => Roda.Common.WhatHappened.OpenOrFolder(Roda.Common.RodaPaths.LogsFolder));
            _panel = new PanelWindow(Center, _options);
            // 13 Dec 2026: the panel stays as it is; the rail is always there, and closing it on Window list or Show
            // desktop was "inexplicable" (the owner). Confirmation dialogs open in the screen's middle, clear of the panel.
            _panel.CommandRequested += id => _runCommand?.Invoke(id);
            _panel.PinChanged += OnPinChanged;
            _panel.MouseEnter += (s, e) => StartEdgeCheck();
            _panel.Closed += (s, e) => { Roda.Common.EverySecond.Stop(OnSlowTick); _edgeTimer.Stop(); };   // when Roda ends its windows close before End: one more tick would show a closed window
            Center.ToastRequested += OnToast;
            BuildStrips();
            _panel.Rest(Target());
            // The panel hears of another scale after it has been moved, or with no change of the screens at all: its place and
            // the time's are counted again. Background: the strip has its new scale by then.
            _panel.DpiChanged += (s, e) =>
            {
                if (e.OriginalSource == _panel) _panel.Dispatcher.BeginInvoke(new Action(() => Native.KeepKeyboard(() => _panel?.MoveTo(Target()))), DispatcherPriority.Background);
            };
            Roda.Common.ScreenWait.Changing += _panel.CutAtEdge;
            Roda.Common.ScreenWait.Settled += OnScreensChanged;
            ScreenRoles.Changed += OnScreensChanged;   // 7 Dec 2026, 1964B
            _edgeTimer.Tick += OnEdgeTick;
            Roda.Common.EverySecond.Start(OnSlowTick);
            if (!_edges.Any) _edgeTimer.Start();   // no strips (the preview rig): no mouse-enter to start it, so it runs all the time

            // Disk space, CPU temperature and Windows Update (1769-1771)
            _sources = new AlertSources(Center);
            _sources.Start();

            // Windows' own notifications (1764, 3270A-3277B)
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
            {
                _toasts = new WindowsToastAlerts(Center, _options);
                _toasts.Start();
            }

            // Timers, stopwatch, alarms and the time-sync check (1914A, 1921B, 1922A; 6 Dec 2026)
            StartClock();

            // A pinned panel is open from the start.
            if (_options.Pinned) Open();
        }

        private void End()
        {
            _edgeTimer.Stop();
#if !RODAPE
            _sleepWarning.Hide();
#endif
            Roda.Common.EverySecond.Stop(OnSlowTick);
            _options.PlacementsChanged -= _onOptionsPlacementsChanged;
            if (_options is IDisposable disp) disp.Dispose();
            if (_panel != null) Roda.Common.ScreenWait.Changing -= _panel.CutAtEdge;
            Roda.Common.ScreenWait.Settled -= OnScreensChanged;
            ScreenRoles.Changed -= OnScreensChanged;
            _sources?.Stop();
            if (_toasts != null && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)) _toasts.Stop();
            StopClock();
            Center.ToastRequested -= OnToast;
            _panel?.ClearGrabs();
            _panel?.Close();
            _panel = null;
            CloseStrips();
        }

        /// <summary>The control channel's "rail" command: opens or closes a rail item's flyout (see PanelWindow.OpenRailItem).</summary>
        public string OpenRailItem(BarObject o, bool open) => _panel?.OpenRailItem(o, open) ?? "no panel";

        private void BuildStrips()
        {
            _edges.Build(_options.Pinned, PanelWindow.PanelWidthDip);
            Roda.Common.StatusColumn.SetPanelScreen(PanelScreen.DeviceName);
        }

        /// <summary>The screen the panel stands on: its strip's (no strips: the primary screen).</summary>
        private Screen PanelScreen => _edges.Current != null ? Screen.FromRectangle(_edges.Current.Bounds) : Screen.PrimaryScreen;

        private void CloseStrips() => _edges.Close();


        /// <summary>Another screen was picked for the panel in Settings.</summary>
        public void MoveToPickedScreen() => OnScreensChanged(this, EventArgs.Empty);

        private bool _following;

        private void OnScreensChanged(object sender, EventArgs e)
        {
            if (_panel == null || _following) return;   // the rooms tell of the same change: once, after them and the bars
            _following = true;
            // Screens came, went or moved: the strips follow, and a pinned panel follows its strip.
            _panel.Dispatcher.BeginInvoke(new Action(() =>
            {
                _following = false;
                if (_panel == null) return;
                Native.KeepKeyboard(() =>
                {
                    BuildStrips();
                    _panel.MoveTo(Target());
                });
            }), DispatcherPriority.Background);
        }

        /// <summary>The pin widens the strip to the panel (programs end at the panel, 1796A), unpinning narrows it.</summary>
        private void OnPinChanged()
        {
            if (_edges.Current == null) return;
            _edges.SetPinned(_options.Pinned, PanelWindow.PanelWidthDip);
            _panel.Dispatcher.BeginInvoke(new Action(() => _panel?.MoveTo(Target())), DispatcherPriority.Background);
        }

        /// <summary>The open panel's rectangle (device pixels): against the right edge of its screen, from the screen's top
        /// edge to its bottom edge, over the ends of the bars (2788B). Closed, only the rail's part of it shows.</summary>
        private System.Drawing.Rectangle Target()
        {
            Screen screen = PanelScreen;
            double scale = _edges.Current != null && _edges.Current.DpiScale > 0 ? _edges.Current.DpiScale : _panel.DpiScale;
            int w = (int)Math.Round(PanelWindow.PanelWidthDip * scale);
            int x = _side == PanelSide.Left ? screen.Bounds.Left : screen.Bounds.Right - w;
            return new System.Drawing.Rectangle(x, screen.Bounds.Top, w, screen.Bounds.Height);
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
            _panel.SetYielded(here);   // the rail steps aside for a full-screen program on its screen
            if (_panel.IsShown && !_options.Pinned && here) { Close(); return; }
            // Roda change (9 Dec 2026, status panel over fullscreen): a pinned panel gets out of the way too, and
            // comes back when the full-screen program leaves the front (mstsc, games, videos)
            switch (_yield.Update(_options.Pinned, _panel.IsShown, here))
            {
                case YieldAction.Hide: Close(); break;
                case YieldAction.Return: Open(); break;
            }
        }

        private readonly FullscreenYield _yield = new FullscreenYield();

        /// <summary>A full-screen program on the screen of this strip (no strips: the primary screen).</summary>
        private bool FullscreenOn(EdgeStrip strip) => EdgeStripSet.FullscreenOn(strip, _fullscreenWindows);

        // For the control channel (1804A): drive the panel without the pointer, and read its state.
        public bool PanelShown => _panel != null && _panel.IsShown;
        public bool Pinned => _options.Pinned;
        public bool PinnedClosed => _options.PinnedClosed;
        public IReadOnlyList<System.Drawing.Rectangle> FullscreenWindows => _fullscreenWindows;
        public System.Drawing.Rectangle? PanelBounds => PanelShown ? _panel.OpenBounds : (System.Drawing.Rectangle?)null;

        /// <summary>The rail (2789C): where it is on screen (device pixels), its window, and its scale.</summary>
        public System.Drawing.Rectangle RailBounds => _panel?.RailBounds ?? System.Drawing.Rectangle.Empty;
        public IntPtr RailHandle => _panel?.RailHandle ?? IntPtr.Zero;
        public double RailDpiScale => _panel?.DpiScale ?? 1;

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
            if (_panel != null && !_panel.IsShown) Open();
        }

        /// <summary>Closes the panel, and its pin with it: the pin keeps the open panel's room on the screen, so left on
        /// it holds the windows short of a panel that is not there.</summary>
        public void ClosePanel()
        {
            if (_panel == null || !_panel.IsShown) return;
            if (_options.Pinned) _panel.SetPinned(false);
            Close();
        }

        /// <summary>Pinning opens the panel; unpinning leaves it open until the pointer has been away a moment (3201: with
        /// the menu bar's arrow gone, the hot edge's rules close it).</summary>
        public void SetPinned(bool pinned)
        {
            if (_panel == null) return;
            if (pinned) OpenPanel();
            _panel.SetPinned(pinned);
            if (pinned || !_panel.IsShown) return;
            _openedByEdge = true;
            _trigger.OpenManually(DateTime.Now);
            StartEdgeCheck();
        }

        /// <summary>The rail's pin (13 Dec 2026; closed too, 23 Dec 2026) holds the panel as it is. Open, it stays open with
        /// its room on the screen; closed, the pointer at the edge no longer opens it. A second click lets go.</summary>
        public void TogglePin()
        {
            if (_panel == null) return;
            if (_panel.IsShown || _options.Pinned) SetPinned(!_options.Pinned);
            else _panel.SetPinnedClosed(!_options.PinnedClosed);
        }

        /// <summary>The status panel's hot key and the bell: opens the panel, or closes it. Open, it stays until closed; a
        /// pinned panel is unpinned by closing it.</summary>
        public void Toggle()
        {
            if (_panel == null) return;
            if (_panel.IsShown) ClosePanel();
            else Open();
        }

        // 3054A: opening and closing both clear the arrow's mark, so an alert that came while the panel was open leaves none
        private void Open() { _openedByEdge = false; Center.MarkSeen(); _panel.SlideIn(Target()); }

        private void Close() { _openedByEdge = false; _trigger.CloseManually(); Center.MarkSeen(); _panel.SlideOut(); }

        private void StartEdgeCheck()
        {
            if (_panel != null && !_edgeTimer.IsEnabled) _edgeTimer.Start();
        }

        private void OnEdgeTick(object sender, EventArgs e)
        {
            if (_panel == null) return;
            System.Drawing.Point p = Cursor.Position;
            bool nearEdge;
            if (_edges.Any)
            {
                EdgeStrip strip = _edges.Current;
                nearEdge = strip != null && EdgeGeometry.AtScreenEdge(_side, strip.Bounds, strip.WorkArea, p,
                    (int)Math.Round(HotEdgeDip * (strip.DpiScale > 0 ? strip.DpiScale : 1)));
            }
            else
            {
                Screen primary = Screen.PrimaryScreen;
                nearEdge = EdgeGeometry.AtScreenEdge(_side, primary.Bounds, primary.WorkingArea, p);
            }

            if (!_panel.IsShown) { _openedByEdge = false; if (_trigger.IsOpen) _trigger.CloseManually(); }
            if (!(_panel.IsShown && !_openedByEdge))   // a panel opened by the arrow or the pin is the arrow's to close
            {
                // 2551A: while a task is being typed, or a menu of the panel is open, the panel stays, wherever the pointer drifts
                bool overPanel = _panel.IsShown && (_panel.OpenBounds.Contains(p) || _panel.IsTyping || _panel.MenuOpen);
                bool suppressed = _options.PinnedClosed || FullscreenOn(_edges.Any ? _edges.Current : null) || Control.MouseButtons != MouseButtons.None;
                EdgeAction a = _trigger.Update(DateTime.Now, nearEdge, overPanel, _options.Pinned, suppressed);
                if (a == EdgeAction.Open) { Open(); _openedByEdge = true; }
                else if (a == EdgeAction.Close) Close();
            }

            bool idle = _edges.Any && (_panel.IsShown
                ? _options.Pinned || !_openedByEdge
                : !_trigger.IsOpen && !nearEdge && !_panel.RailBounds.Contains(p));
            if (idle) _edgeTimer.Stop();
        }

        private void OnToast(Alert alert)
        {
            try { new ToastWindow(alert).ShowToast(); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Action centre: toast failed: " + ex.Message); }
        }

        /// <summary>Once a second (2690A): the slow jobs.</summary>
        private void OnSlowTick(object sender, EventArgs e)
        {
            if (_panel == null) return;

            PresentingByWindows = Native.WindowsIsPresenting();
            Center.SetPresenting(PresentingByHand || PresentingByWindows);
            Center.ExpireOld();   // expired alerts go to the history
            PollClock();          // timers, alarms, the day's task alert
            _panel.TickRailClock();
            SecondPassed?.Invoke();
            _panel.KeepRailOnTopTick();
#if !RODAPE
            _sleepWarning.Tick(PresentingByHand || PresentingByWindows || _fullscreenWindows.Count > 0);
#endif
            if (!_edgeTimer.IsEnabled && _panel.RailBounds.Contains(Cursor.Position)) StartEdgeCheck();   // a mouse-enter that was missed
        }
    }
}
