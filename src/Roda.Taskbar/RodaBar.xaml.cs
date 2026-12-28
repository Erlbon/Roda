// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The RodaPE window bar (see RodaBar.xaml). Its list of windows is ManagedShell's list PLUS our own sweep of every
// top-level window once a second (card 426; was twice), so a window ManagedShell skipped still gets an entry (each such window is named
// once in Cairo's log). The bar never takes the focus (like Cairo's dock), so "the window in front" stays the
// user's window while they click on the bar.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;
using Roda.InfoStamp;
using Roda.Infrastructure.ObjectModel;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using ManagedShell.WindowsTasks;

namespace Roda.Taskbar
{
    public partial class RodaBar : RodaAppBarWindow
    {
        public const double BarHeight = 44;          // question 120B: the height the Ianitor panel already reserves
        private const double EntryMaxWidth = 220;
        private const double EntryMinWidth = 26;     // icon only (see RodaBarEntry.ShowText); keeps ~35 windows on 1024 px
        private const double EntryMargin = 4;        // 2 left + 2 right in the template
        private static readonly TimeSpan NewRingTime = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan StartupGrace = TimeSpan.FromSeconds(3);
        // RodaPE change (2 Dec 2026, card 426): the sweep runs every second (was 500 ms) on the UI thread; a window
        // without an icon gets at most 3 native icon tries (each up to three 100 ms WM_GETICON calls), not for ever.
        private const int MaxIconTries = 3;
        // when each try may run, counted from the window's first sighting (a window often sets its icon a moment late)
        private static readonly TimeSpan[] IconTryAfter = { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10) };

        private readonly ShellManager _shellManager;
        // Roda change (5 Dec 2026, 1621B, the owner): the pinned programs (card 489) are removed from RodaBar, with the
        // Programs list it read them from; git history keeps the code.
        private readonly Settings _settings;
        private readonly ObservableCollection<RodaBarEntry> _entries = new ObservableCollection<RodaBarEntry>();
        private readonly HashSet<IntPtr> _loggedSweepAdds = new HashSet<IntPtr>();
        private readonly Dictionary<ApplicationWindow, ApplicationWindow.GetButtonRectEventHandler> _watched = new Dictionary<ApplicationWindow, ApplicationWindow.GetButtonRectEventHandler>();
        // Roda change (2 Dec 2026, card 499): Show desktop is shared by every bar (one per screen, card 491) and by Win+D,
        // so the windows it minimised and the one that was in front are kept once, not per bar.
        private static readonly List<IntPtr> _hiddenByShowDesktop = new List<IntPtr>();
        private static readonly List<RodaBar> Bars = new List<RodaBar>();
        private static readonly TitleNumbers TitleNumbers = new TitleNumbers();
        private static readonly WindowOrder WindowOrder = new WindowOrder();
        private readonly DateTime _startedAt = DateTime.Now;
        private IntPtr _lastActive = IntPtr.Zero;
        private static IntPtr _frontBeforeShowDesktop = IntPtr.Zero;
        private DateTime _popupClosedAt = DateTime.MinValue;
        private DateTime _switchClosedAt = DateTime.MinValue;
        private bool _refreshQueued;
        private int _tick;

        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        private const uint GA_ROOTOWNER = 3;

        public RodaBar(IRodaApplication rodaApplication,
            ShellManager shellManager,
            IWindowManager windowManager,
            Settings settings,
            AppBarScreen screen,
            int modeSetting)
            : base(rodaApplication, shellManager, windowManager, screen, settings.TaskbarEdge, modeSetting, BarHeight)
        {
            InitializeComponent();
            _onlyWhenNeeded = modeSetting == Settings.WindowBarHidesWhenNeeded;
            if (AppBarMode == AppBarMode.AutoHide) SetUpHiding(settings);
#if RODAPE
            Title = "RodaPE window bar";
#else
            AllowsTransparency = true;   // for every theme: a see-through one can be chosen while the bar stands, and a shown window cannot change this
            ground.Rule = null;   // 28 Dec 2026, the owner: a single line; over an empty bar the double one looked like a window trapped at the screen's foot
#endif
            SetResourceReference(SurfaceBlurProperty, "RodaSurfaceBlur");   // 1878B (6 Dec 2026)
            IsVisibleChanged += (s, e) => ShellLogger.Debug($"RodaBar: visible = {e.NewValue}");   // RodaPE (1 Dec): hidden vs hung; Debug level (card 434A)
            _shellManager = shellManager;
            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;   // Roda (3 Dec 2026, 841A, 842B): switches apply at once
            ApplyPopupSide();
#if !RODAPE
            StatusColumn.Changed += StatusColumn_Changed;   // the panel pinned or unpinned: the bar's end follows
#endif
            ApplyButtonNames();

            DesiredHeight = BarHeight;
            ProcessScreenChanges = !Screen.Primary && !_settings.EnableMenuBarMultiMon;

            barItems.ItemsSource = _entries;
            listItems.ItemsSource = _entries;
            switchItems.ItemsSource = _entries;
            _entries.CollectionChanged += (s, e) => { UpdateCount(); UpdateEntryWidths(); };
            // 2789C (13 Dec 2026): a press outside closes the list, but Closed comes later than the click on the rail's
            // Window list button (seen in the Roda-Test VM), which then opened the list again; the press is the moment
            Mouse.AddPreviewMouseDownOutsideCapturedElementHandler(listPopup, (s, e) => _popupClosedAt = DateTime.Now);

            if (MsWindows is INotifyCollectionChanged ncc)
            {
                ncc.CollectionChanged += TasksWindows_CollectionChanged;
            }

            EverySecond.Start(Sweep);

            Loaded += RodaBar_Loaded;
            ContentRendered += (s, e) => RepaintLater();
            Bars.Add(this);
            TitleBarPins.Start();   // Roda (3 Dec 2026, 854A): keep-on-top pins on title bars; started once for all bars
            ShellLogger.Info("RodaBar: the RodaPE window bar started (in place of Cairo's dock).");
        }

        /// <summary>Preview only (the laptop test harness, never Cairo): no ShellManager, no app bar, no Settings.
        /// The window is never shown; the harness hosts its content in an ordinary window. With a live sweep, the
        /// entries are this PC's real windows; without, the harness fills PreviewEntries itself.</summary>
        public RodaBar(bool liveSweep) : base()
        {
            InitializeComponent();
            barItems.ItemsSource = _entries;
            listItems.ItemsSource = _entries;
            switchItems.ItemsSource = _entries;
            _entries.CollectionChanged += (s, e) => { UpdateCount(); UpdateEntryWidths(); };
            if (liveSweep) EverySecond.Start(Sweep);
        }

        /// <summary>Preview only: the Switch overlay popup.</summary>
        public Popup PreviewSwitchPopup => switchPopup;

        /// <summary>Preview only: the entries, for a harness that fills them by hand.</summary>
        public ObservableCollection<RodaBarEntry> PreviewEntries => _entries;

        /// <summary>Preview only: the popup's border, so a harness can render the window list.</summary>
        public Popup PreviewListPopup => listPopup;

        #region Hiding by itself (867)
        private ContextMenu _menu;
        private bool _mayHide;
        private readonly bool _onlyWhenNeeded;   // 933: hides only while the window in front lies in the bar's place
        private bool _reached;

        private void SetUpHiding(Settings settings)
        {
            AllowsTransparency = true;   // the empty window the bar leaves behind must not cover the program under it
            AutoHideElement = this;
            AutoHideShowDelayMs = settings.AutoHideShowDelayMs;
            FitStrip();
            PropertyChanged += (s, e) => { if (e.PropertyName == nameof(AllowAutoHide)) _mayHide = AllowAutoHide; };
            foreach (Popup popup in new[] { listPopup, switchPopup })
            {
                popup.Opened += (s, e) => HideOrStay();
                popup.Closed += (s, e) => HideOrStay();
            }
            IsKeyboardFocusWithinChanged += (s, e) => HideOrStay();
            // a drag has to reach the strip that is left, not only a button
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = DragDropEffects.None; e.Handled = true; };
        }

        protected override bool ShouldAllowAutoHide() =>
            base.ShouldAllowAutoHide() && (!_onlyWhenNeeded || _reached) && !listPopup.IsOpen && !switchPopup.IsOpen && _menu?.IsOpen != true
            // a pressed button keeps WPF's focus, though the bar never comes to the front by a press
            && !(IsKeyboardFocusWithin && RodaBarNative.GetForegroundWindow() == Handle)
#if !RODAPE
            && _picture?.IsVisible != true
#endif
            && !_dragging
            && !_entries.Any(x => x.State == RodaBarState.Attention);   // as on Windows' own taskbar: out until that window is opened

        /// <summary>For the reasons to stay that ManagedShell does not follow itself (it follows the pointer and a drag).</summary>
        private void HideOrStay()
        {
            if (AllowAutoHide != _mayHide) OnPropertyChanged(nameof(AllowAutoHide));
        }

        /// <summary>What stays in sight of the hidden bar: more where the pointer does not stop at the edge but runs on to the next screen.</summary>
        private void FitStrip()
        {
            double strip = AppBars.PointerStopsAt(AppBarEdge, Screen.Bounds, _windowManager.ScreenState.Select(s => s.Bounds)) ? 2 : 6;
            if (AutoHideShowMargin == strip) return;
            AutoHideShowMargin = strip;
            OnPropertyChanged(nameof(AllowAutoHide));
        }

        protected override void OnFullScreenEnter(FullScreenApp app)
        {
            // With no bar that keeps its space on this screen, a maximised window that draws its own title counts as full screen
            // too, and the bar would lie under it, out of reach.
            if (AppBarMode == AppBarMode.AutoHide && RodaBarNative.IsZoomed(app.hWnd) && RodaBarNative.HasTitle(app.hWnd)) return;
            base.OnFullScreenEnter(app);
        }
        #endregion

        #region Window setup
        // A bar made where the one just closed stood (Roda makes the bars again after the Windows apps host starts) can
        // show only part of itself for good; a Win32 redraw makes Windows take the whole window again (seen in the VM).
        private void RepaintLater()
        {
            foreach (int ms in new[] { 300, 1500, 4000 })
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    if (IsVisible) RodaBarNative.Repaint(Handle);
                };
                t.Start();
            }
        }

        private void RodaBar_Loaded(object sender, RoutedEventArgs e)
        {
            // Never take the focus, like Cairo's dock: the window in front stays the user's window.
            NativeMethods.SetWindowLong(Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE,
                NativeMethods.GetWindowLong(Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_NOACTIVATE);
#if !RODAPE
            if (_settings != null)   // not in the preview harness
            {
                Desktops.Changed -= Desktops_Changed;
                Desktops.Changed += Desktops_Changed;   // 2199A: the list follows a desktop switch at once
            }
#endif
            Refresh();
        }

#if !RODAPE
        private void Desktops_Changed(object sender, EventArgs e) => QueueRefresh();
#endif

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            MenuKeyboard.Follow(this, always: true);
            MenuKeyboard.Follow(listPopup);
            MenuKeyboard.Follow(switchPopup);
            SetFullWidth();
            SetBlur(SurfaceBlur);
        }

        // Roda addition (6 Dec 2026, 1878B 1880A): blur behind the bar while the theme is see-through and "Blur behind"
        // is on. The theme service sets the resource RodaSurfaceBlur; the bar follows it.
        private static readonly DependencyProperty SurfaceBlurProperty = DependencyProperty.Register(
            nameof(SurfaceBlur), typeof(bool), typeof(RodaBar), new PropertyMetadata(false, (d, e) =>
            {
                var bar = (RodaBar)d;
                if (bar.Handle != IntPtr.Zero) bar.SetBlur((bool)e.NewValue);
            }));

        private bool SurfaceBlur => (bool)GetValue(SurfaceBlurProperty);

        private void SetFullWidth()
        {
            Left = Screen.Bounds.Left / DpiScale;
            Width = Screen.Bounds.Width / DpiScale;
        }

        public override bool UpdatePosition()
        {
            SetFullWidth();
            bool changed = base.UpdatePosition();
            if (AppBarMode == AppBarMode.AutoHide) FitStrip();
            UpdateEntryWidths();
            return changed;
        }

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(NativeMethods.MA_NOACTIVATE);
            }
#if !RODAPE
            StatusColumn.BarMessage(hwnd, msg, lParam);   // 2788B: the rail goes back on top of the bar's end
#endif
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        protected override void CustomClosing()
        {
            if (_windowManager?.IsSettingDisplays == true || AllowClose)
            {
                EverySecond.Stop(Sweep);
                if (MsWindows is INotifyCollectionChanged ncc)
                {
                    ncc.CollectionChanged -= TasksWindows_CollectionChanged;
                }
                foreach (var w in _watched) { w.Key.PropertyChanged -= TaskWindow_PropertyChanged; w.Key.GetButtonRect -= w.Value; }
                _watched.Clear();
                Bars.Remove(this);
                TitleBarPins.Stop();    // the last bar to close takes the pins away
                if (_settings != null) _settings.PropertyChanged -= Settings_PropertyChanged;
#if !RODAPE
                if (Roda.VirtualDesktops.DesktopService.Instance != null) Roda.VirtualDesktops.DesktopService.Instance.Changed -= Desktops_Changed;
                StatusColumn.Changed -= StatusColumn_Changed;
                HidePicture();
                _media?.Dispose();
                _picture?.Close();
#endif
            }
        }

#if !RODAPE
        private void StatusColumn_Changed() => Dispatcher.BeginInvoke(new Action(ApplyButtonNames));
#endif
        #endregion

        #region The list of windows
        /// <summary>ManagedShell's window collection (the source behind Tasks.GroupedWindows).</summary>
        private System.Collections.IEnumerable MsWindows => _shellManager?.Tasks?.GroupedWindows?.SourceCollection;

        private void TasksWindows_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) => QueueRefresh();
        private void TaskWindow_PropertyChanged(object sender, PropertyChangedEventArgs e) => QueueRefresh();

        private void QueueRefresh()
        {
            if (_refreshQueued) return;
            _refreshQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Refresh));
        }

        private void Sweep(object sender, EventArgs e) => Refresh();

        private void Refresh()
        {
            _refreshQueued = false;
            _tick++;
            if (_onlyWhenNeeded)
            {
                // the sweep that is there already, and at once when ManagedShell's shell hook reports another window in front
                bool reached = RodaBarNative.ActiveWindowReachesInto(Handle);
                if (reached != _reached)
                {
                    _reached = reached;
                    HideOrStay();
                }
            }
            try
            {
                // ManagedShell's windows (they carry the "asking for attention" state from the shell hook).
                var msByHandle = new Dictionary<IntPtr, ApplicationWindow>();
                var msWindows = MsWindows?.OfType<ApplicationWindow>().ToList();
                if (msWindows != null)
                {
                    foreach (var w in msWindows)
                    {
                        if (w == null) continue;
                        if (!_watched.ContainsKey(w)) Watch(w);
                        if (w.ShowInTaskbar && RodaBarNative.IsWindow(w.Handle)) msByHandle[w.Handle] = w;
                    }
                    foreach (var gone in _watched.Keys.Where(w => !msWindows.Contains(w)).ToList())
                    {
                        gone.PropertyChanged -= TaskWindow_PropertyChanged;
                        gone.GetButtonRect -= _watched[gone];
                        _watched.Remove(gone);
                    }
                }

                // Our own sweep: every window a classic Windows taskbar would show.
                var wanted = new List<IntPtr>(msByHandle.Keys);
                foreach (IntPtr h in RodaBarNative.FindTaskbarWindows())
                {
                    if (!msByHandle.ContainsKey(h)) wanted.Add(h);
                }
                // Roda change (2 Dec 2026, card 491): with a bar on every screen, each bar keeps the windows of its own
                // screen (Cairo's "Taskbar multi-monitor mode" setting, which Cairo's old taskbar used and RodaBar ignored).
#if !RODAPE
                DesktopFilter(wanted);   // Roda addition (7 Dec 2026, 2199A): Windows' "this desktop only / all desktops"
#endif
                wanted.RemoveAll(h => !ShowsWindow(h) || RoomOf(h) is var room && room != IntPtr.Zero && room != h);   // 4390A: the room has one button
                var wantedSet = new HashSet<IntPtr>(wanted);

                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (wantedSet.Contains(_entries[i].Handle)) continue;
#if !RODAPE
                    if (_entries[i] == _pointed) HidePicture();   // its button goes without the pointer leaving it
#endif
                    _entries.RemoveAt(i);
                }
                // RodaPE change (2 Dec 2026, card 426): the "already logged" list is trimmed when windows go (it only grew)
                _loggedSweepAdds.RemoveWhere(h => !wantedSet.Contains(h));

                var have = new HashSet<IntPtr>(_entries.Select(x => x.Handle));
                foreach (IntPtr h in wanted)
                {
                    if (have.Contains(h)) continue;
                    var entry = new RodaBarEntry(h)
                    {
                        ExePath = SafeExePath(h),
                        ProgramTextMode = ProgramTextMode,
                        Flat = _settings?.RodaBarFlatEntries ?? false,
                        IsNew = DateTime.Now - _startedAt > StartupGrace
                    };
                    _entries.Add(entry);
                    have.Add(h);
                }
                Arrange();

                IntPtr fg = RodaBarNative.GetForegroundWindow();
                IntPtr fgRoot = fg == IntPtr.Zero ? IntPtr.Zero : GetAncestor(fg, GA_ROOTOWNER);
                bool fgIsOurs = fg == Handle || (fg != IntPtr.Zero && RodaBarNative.GetProcessId(fg) == RodaBarNative.OwnPid);
                if (RoomOf(fgRoot) is var frontRoom && frontRoom != IntPtr.Zero) (fg, fgRoot, fgIsOurs) = (frontRoom, frontRoom, false);
                if (!fgIsOurs) _lastActive = fg;

                foreach (var entry in _entries)
                {
                    msByHandle.TryGetValue(entry.Handle, out var mw);
                    entry.Window = mw;
                    if (mw == null && !entry.FoundBySweep)
                    {
                        entry.FoundBySweep = true;
                    }
                    else if (mw != null)
                    {
                        entry.FoundBySweep = false;
                    }
                    if (entry.FoundBySweep && _loggedSweepAdds.Add(entry.Handle))
                    {
                        // RodaPE change (2 Dec 2026, card 434A): Debug level (was Info, one line per swept window)
                        ShellLogger.Debug($"RodaBar: added a window that ManagedShell did not list: a window of {entry.FileName}");
                    }

                    string title = RodaBarNative.GetTitle(entry.Handle);
                    if (string.IsNullOrEmpty(title) && mw != null) title = mw.Title ?? "";
                    entry.Title = title;

                    // 2592A: the program's own name, only while the line shows it (asked until it is found; cached)
                    if (entry.ProgramTextMode == 3 && string.IsNullOrEmpty(entry.ProgramName))
                        entry.ProgramName = ProgramNames.Resolve(entry.Handle, entry.ExePath);

                    if (entry.Icon == null && mw?.Icon != null && !LinuxWindows.Is(entry.ExePath))
                    {
                        entry.Icon = mw.Icon; // ManagedShell's icon costs nothing here: always taken when it comes
                    }
                    else if (entry.Icon == null && !entry.IconLoading && entry.IconTries < MaxIconTries
                             && DateTime.Now - entry.FirstSeen >= IconTryAfter[entry.IconTries])
                    {
                        entry.IconTries++; // RodaPE change (2 Dec 2026, card 426): gives up after 3 tries
                        FetchIconInBackground(entry); // RodaPE change (2 Dec 2026, card 446): no longer on the UI thread
                    }

                    // 870: progress strip and badge, as the program set them through the taskbar
                    var progress = Roda.Common.TaskProgress.KindOf(mw == null ? 0 : (int)mw.ProgressState);
                    entry.Progress = progress;
                    entry.ProgressFraction = Roda.Common.TaskProgress.Fraction(progress, mw?.ProgressValue ?? 0);
                    entry.OverlayIcon = mw?.OverlayIcon;
                    entry.OverlayText = mw?.OverlayIconDescription;

                    entry.State = ComputeState(entry, mw, fgIsOurs ? _lastActive : fg, fgIsOurs ? RootOf(_lastActive) : fgRoot);
                    entry.IsTopmost = RodaBarNative.IsTopmost(entry.Handle);
#if !RODAPE
                    UpdateDesktopMark(entry);   // 2199A
#endif

                    if (entry.IsNew && DateTime.Now - entry.FirstSeen > NewRingTime) entry.IsNew = false;
                }

                int[] numbers = TitleNumbers.For(_entries.Select(x => (x.Handle, x.Title)).ToList(), RodaBarNative.IsWindow);
                for (int i = 0; i < numbers.Length; i++) _entries[i].TitleNumber = numbers[i];

                if (_hiddenByShowDesktop.Count > 0 && _hiddenByShowDesktop.All(h => !RodaBarNative.IsWindow(h)))
                {
                    _hiddenByShowDesktop.Clear();
                }
                // card 499: every bar shows the shared Show-desktop state
                btnDesktop.IsChecked = _hiddenByShowDesktop.Count > 0;
                HideOrStay();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"RodaBar: refresh failed: {ex.Message}");
            }
        }

        /// <summary>RodaPE change (2 Dec 2026, card 446): the window's own icon (WM_GETICON, up to 3 x 100 ms when the
        /// program is busy) or its program file's icon (a disk read) is fetched on an icon thread (Roda's, 2833), not on
        /// the UI thread, so the bars and menus never stand still waiting on another program. One fetch per entry at a
        /// time; the icon is frozen by RodaBarNative and set back on the UI thread.</summary>
        private void FetchIconInBackground(RodaBarEntry entry)
        {
            entry.IconLoading = true;
            IntPtr h = entry.Handle;
            // 2833 (B2, 12 Dec 2026): on Roda's icon worker, with a time limit; a program whose icon missed twice keeps
            // the plain window glyph for the session.
            string exe = SafeExePath(h);
            IconOf(h, exe).ContinueWith(done =>
            {
                ImageSource icon = done.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? done.Result : null;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    entry.IconLoading = false;
                    if (icon != null && entry.Icon == null) entry.Icon = icon;
                }));
            }, System.Threading.Tasks.TaskScheduler.Default);
        }

        /// <summary>The window's icon, else its program file's, read on Roda's icon thread.</summary>
        public static System.Threading.Tasks.Task<ImageSource> IconOf(IntPtr window) => IconOf(window, SafeExePath(window));

        private static System.Threading.Tasks.Task<ImageSource> IconOf(IntPtr window, string exe) =>
            Roda.Common.IconWork.Shared.Run(Roda.Common.IconWork.KindOf(exe), () => LinuxWindows.Is(exe)
                ? RodaBarNative.GetFileIcon(LinuxWindows.IconFileOf(window))
                : RodaBarNative.GetWindowIcon(window) ?? RodaBarNative.GetFileIcon(exe));

        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        /// <summary>Card 491: does this bar list window h? The setting TaskbarMultiMonMode as in Cairo's old taskbar:
        /// 0 = every bar lists every window; 1 = each bar its own screen's windows (the default); 2 = the main screen's
        /// bar lists every window, the others their own. A window on a screen without a bar goes to the main bar.</summary>
        private bool ShowsWindow(IntPtr h)
        {
            if (_settings == null || Screen == null) return true;   // preview harness
            if (!_settings.EnableTaskbarMultiMon || _settings.TaskbarMultiMonMode == 0) return true;
            if (_settings.TaskbarMultiMonMode == 2 && Screen.Primary) return true;
            IntPtr monitor = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
            if (monitor == Screen.HMonitor) return true;
            return Screen.Primary && !Bars.Any(b => b != this && b.Screen != null && b.Screen.HMonitor == monitor);
        }

        private void Watch(ApplicationWindow w)
        {
            w.PropertyChanged += TaskWindow_PropertyChanged;
            ApplicationWindow.GetButtonRectEventHandler answer = (ref ManagedShell.Interop.NativeMethods.ShortRect rect) => AnswerButtonRect(w.Handle, ref rect);
            w.GetButtonRect += answer;
            _watched[w] = answer;
        }

        /// <summary>Card 872, RetroBar's way (Apache): Windows asks the shell where a window's button is, and plays its own
        /// minimise and restore animation there (Windows' own setting for window animations decides if it plays at all).
        /// Answered only while this bar lists the window and its button is on this bar's screen; otherwise the rectangle is
        /// left empty and Windows does what it does without an answer. It runs in Windows' wait for the shell, so it is
        /// short, and an error here must not reach the shell hook.</summary>
        private void AnswerButtonRect(IntPtr handle, ref ManagedShell.Interop.NativeMethods.ShortRect rect)
        {
            if (rect.Right > rect.Left) return;   // another bar listing the window has answered
            try
            {
                var entry = _entries.FirstOrDefault(x => x.Handle == handle);
                if (entry == null || Screen == null) return;
                if (!(barItems.ItemContainerGenerator.ContainerFromItem(entry) is FrameworkElement button) || !button.IsVisible) return;
                Point topLeft = button.PointToScreen(new Point(0, 0));
                Point bottomRight = button.PointToScreen(new Point(button.ActualWidth, button.ActualHeight));
                if (!Screen.Bounds.Contains(new System.Drawing.Point((int)(topLeft.X + bottomRight.X) / 2, (int)(topLeft.Y + bottomRight.Y) / 2))) return;   // a hidden bar sits out of sight
                rect.Left = (short)topLeft.X;
                rect.Top = (short)topLeft.Y;
                rect.Right = (short)bottomRight.X;
                rect.Bottom = (short)bottomRight.Y;
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"RodaBar: no button rectangle given: {ex.Message}");
            }
        }

        /// <summary>The window of the room h is in, or h itself when it is one; zero for any other window.</summary>
        private static IntPtr RoomOf(IntPtr h) => Roda.Common.FeatureScreens.RoomWindowOf?.Invoke(h) ?? IntPtr.Zero;

        private static IntPtr RootOf(IntPtr h) => h == IntPtr.Zero ? IntPtr.Zero : GetAncestor(h, GA_ROOTOWNER);

        private static RodaBarState ComputeState(RodaBarEntry entry, ApplicationWindow mw, IntPtr fg, IntPtr fgRoot)
        {
            IntPtr h = entry.Handle;
            if (RodaBarNative.IsHungAppWindow(h)) return RodaBarState.NotResponding;
            bool iconic = RodaBarNative.IsIconic(h);
            if (!iconic && (fg == h || fgRoot == h))
            {
                entry.AttentionLatched = false;
                return RodaBarState.Active;
            }
            if (mw != null && mw.State == ApplicationWindow.WindowState.Flashing) entry.AttentionLatched = true;
            if (entry.AttentionLatched) return RodaBarState.Attention;
            return iconic ? RodaBarState.Minimized : RodaBarState.Normal;
        }

        private static string SafeExePath(IntPtr h)
        {
            try { return RodaBarNative.GetExePath(h); } catch { return ""; }
        }

        #region Roda switches (3 Dec 2026, 841A and 842B)
        /// <summary>Settings.RodaBarProgramText, kept to 0-3 (1, the file name, when there are no Settings). 3, the
        /// program's own name (2592A, 10 Dec 2026), is not in RodaPE: there the file name is the useful fact.</summary>
        private int ProgramTextMode
        {
            get
            {
                int mode = _settings?.RodaBarProgramText ?? 1;
#if RODAPE
                int top = 2;
#else
                int top = 3;
#endif
                return mode < 0 || mode > top ? 1 : mode;
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.ShowRodaBarButtonNames) || e.PropertyName == nameof(Settings.ShowRodaBarSwitch)
                || e.PropertyName == nameof(Settings.EnableMenuExtraActionCenter))
            {
                ApplyButtonNames();
            }
            else if (e.PropertyName == nameof(Settings.TaskbarEdge))
            {
                PeekDuringAutoHide();
                AppBarEdge = _settings.TaskbarEdge;
                ApplyPopupSide();
                ApplyButtonNames();
                UpdatePosition();
                if (EnvironmentHelper.IsAppRunningAsShell) _appBarManager.SetWorkArea(Screen);
            }
            else if (e.PropertyName == nameof(Settings.AutoHideShowDelayMs))
            {
                AutoHideShowDelayMs = _settings.AutoHideShowDelayMs;
            }
            else if (e.PropertyName == nameof(Settings.RodaBarFlatEntries))
            {
                foreach (var entry in _entries) entry.Flat = _settings.RodaBarFlatEntries;
            }
            else if (e.PropertyName == nameof(Settings.RodaBarProgramText))
            {
                int mode = ProgramTextMode;
                foreach (var entry in _entries) entry.ProgramTextMode = mode;
            }
        }

        /// <summary>The names beside the icons on the four buttons; off, the buttons are icons only (tooltips stay).</summary>
        private void ApplyButtonNames()
        {
            ApplyFoot();
            bool show = _settings?.ShowRodaBarButtonNames ?? true;
            var v = show ? Visibility.Visible : Visibility.Collapsed;
            nameDesktop.Visibility = v;
            nameList.Visibility = v;
            nameSwitch.Visibility = v;
            // 8 Dec 2026: the Switch button only when ticked in Settings > Taskbar (off by default)
            btnSwitch.Visibility = (_settings?.ShowRodaBarSwitch ?? false) ? Visibility.Visible : Visibility.Collapsed;
            // The window count stays beside the list icon; without the name it needs less room on its left.
            txtCount.Margin = show ? new Thickness(5, 0, 0, 0) : new Thickness(4, 0, 0, 0);
        }
        /// <summary>Roda addition (10 Dec 2026, 2613A; the rail 12 Dec 2026, 2788B, 2789C): where the status panel's rail
        /// runs down the right edge, the bar ends where the rail begins, without Show desktop and Window list. RodaPE keeps
        /// its bar as it was.</summary>
        private void ApplyFoot()
        {
#if !RODAPE
            bool belongs = StatusColumn.BelongsOn(_settings?.EnableMenuExtraActionCenter ?? false, false, false,
                Screen == null || StatusColumn.PanelIsOn(Screen.DeviceName));
            // pinned, the whole panel keeps its room, and the bar ends at it as the windows do (14 Dec 2026: it ran under it)
            double column = belongs ? (StatusColumn.IsOpen && StatusColumn.IsPinned ? StatusColumn.PanelWidth : StatusColumn.RailWidth) : 0;
            // at the screen's head (bars swapped) the bar shares the top edge with the corner clock, as the menu bar does
            if (belongs && AppBarEdge == AppBarEdge.Top) column = StatusColumn.IsOpen ? StatusColumn.PanelWidth : StatusColumn.CornerWidth;
            // swapped sides: the rail is at the left edge, so the bar starts after it instead
            foot.Margin = new Thickness(0, 0, StatusColumn.OnLeft ? 0 : column, 0);
            bool atTop = AppBarEdge == AppBarEdge.Top;
            barRoot.Margin = new Thickness(4 + (StatusColumn.OnLeft ? column : 0), atTop ? 0 : 1, 4, atTop ? 1 : 0);   // clear of the line
            // not before the panel has slid open, or the desktop would show beside it; at the screen's head the time has no ground of its own
            double bare = !belongs || atTop ? 0 : StatusColumn.StandsOpen ? StatusColumn.PanelWidth : StatusColumn.RailWidth;
            ground.Margin = new Thickness(StatusColumn.OnLeft ? bare : 0, 0, StatusColumn.OnLeft ? 0 : bare, 0);
            btnDesktop.Visibility = belongs ? Visibility.Collapsed : Visibility.Visible;
            btnList.Visibility = btnDesktop.Visibility;
            if (!belongs)
            {
                // the list opens over its own button again (ToggleWindowList placed it beside the rail)
                listPopup.PlacementTarget = btnList;
                ApplyPopupSide();
                listPopup.PlacementRectangle = Rect.Empty;
            }
#endif
        }

        #endregion

        /// <summary>The window list opens on the side of its button that faces the desktop: above with the bar at the
        /// screen's foot, below it at the head.</summary>
        private void ApplyPopupSide()
        {
            bool atTop = AppBarEdge == AppBarEdge.Top;
            listPopup.Placement = atTop ? PlacementMode.Bottom : PlacementMode.Top;
            listPopup.VerticalOffset = atTop ? 4 : -4;
            listPanel.RuleEdge = atTop ? Dock.Bottom : Dock.Top;
        }

        private void UpdateCount()
        {
            txtCount.Text = "(" + _entries.Count + ")";
            System.Windows.Automation.AutomationProperties.SetName(btnList, AutoTranslate.Text($"Window list ({_entries.Count})"));
            txtListHead.Text = $"Open windows: {_entries.Count}"; // RodaPE change (2 Dec 2026, card 441): the ternary had two equal branches
            txtListEmpty.Visibility = _entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            txtSwitchEmpty.Visibility = txtListEmpty.Visibility;
        }

        private void BarItems_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateEntryWidths();

        /// <summary>Equal widths (question 112): as wide as 220 px, all shrinking together when there are many.</summary>
        private void UpdateEntryWidths()
        {
            if (_entries.Count == 0) return;
            double avail = barItems.ActualWidth;
            if (avail <= 0) return;
            double w = Math.Floor(avail / _entries.Count) - EntryMargin;
            w = Math.Max(EntryMinWidth, Math.Min(EntryMaxWidth, w));
            foreach (var entry in _entries) entry.Width = w;
        }
        #endregion

        #region Dragging a button to another place (4381A)
        private AccessibleBorder _held;
        private double _heldAt;
        private bool _dragging;

        private void Arrange()
        {
            List<IntPtr> order = WindowOrder.For(_entries.Select(x => x.Handle).ToList(), RodaBarNative.IsWindow);
            for (int i = 0; i < order.Count; i++)
            {
                int at = i;
                while (_entries[at].Handle != order[i]) at++;
                if (at != i) _entries.Move(at, i);
            }
        }

        private void Entry_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _held = (AccessibleBorder)sender;
            _heldAt = e.GetPosition(barItems).X;
        }

        private void BarItems_MouseMove(object sender, MouseEventArgs e)
        {
            if (_held == null) return;
            if (e.LeftButton != MouseButtonState.Pressed)   // let go outside the buttons
            {
                if (!_dragging) _held = null;
                return;
            }
            var entry = EntryOf(_held);
            if (entry == null) return;   // its window closed meanwhile
            double x = e.GetPosition(barItems).X;
            if (!_dragging && Math.Abs(x - _heldAt) < SystemParameters.MinimumHorizontalDragDistance) return;
            // a drag starts at the next button's place, so a click with an unsteady hand stays a click
            int place = Math.Max(0, Math.Min(_entries.Count - 1, (int)(x / (entry.Width + EntryMargin))));
            if (_entries[place] == entry) return;
            if (!_dragging)
            {
                // the whole row, not the button: a button is taken out and put back when it moves
                if (!Mouse.Capture(barItems, CaptureMode.SubTree)) return;
                _dragging = true;
#if !RODAPE
                HidePicture();
#endif
            }
            WindowOrder.Move(entry.Handle, _entries[place].Handle);
            foreach (RodaBar bar in Bars) bar.Arrange();
        }

        private void BarItems_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            e.Handled = true;   // the end of a drag is not a click
            barItems.ReleaseMouseCapture();
        }

        private void BarItems_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;   // a close button's own press
            _dragging = false;
            _held.IsPressed = false;
            _held = null;
            HideOrStay();
        }
        #endregion

        #region Clicks
        private static RodaBarEntry EntryOf(object sender) => (sender as FrameworkElement)?.DataContext as RodaBarEntry;

        private void Entry_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
#if !RODAPE
            HidePicture();
#endif
            // 868: Ctrl+Shift+click starts a new copy as administrator, as on Windows' own taskbar
            if (RunAsAdministrator.IsRequested(Keyboard.Modifiers) && RunAsAdministrator.CanRun(entry.ExePath))
            {
                RunAsAdministrator.Start(entry.ExePath);
                return;
            }
            // As in Windows: a click on the window in front minimises it; any other click brings it to the front.
            if (entry.State == RodaBarState.Active)
            {
                if (RodaBarNative.CanMinimize(entry.Handle)) RodaBarNative.Minimize(entry.Handle);
            }
            else
            {
                Activate(entry);
            }
            QueueRefresh();
        }

        // 868 (16 Dec 2026): a middle-click starts a new copy of the program, or closes the window (Settings > Window
        // bar: "Middle-click action"); Shift+middle-click does the other one. A Store app's window or a File Explorer
        // window gives no program file to start (RunAsAdministrator.CanRun), so a new copy does nothing there.
        private void Entry_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Middle) return;
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
            bool close = _settings.TaskbarMiddleClick == 1;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) close = !close;
            if (close) RodaBarNative.Close(entry.Handle);
            else RunAsAdministrator.StartNewCopy(entry.ExePath);
            QueueRefresh();
        }

        #region The picture above a button (3260A, 3261A)
        // RodaPE keeps the text tip, so there the two handlers do nothing
#if !RODAPE
        private static readonly TimeSpan PictureRest = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan PictureFollow = TimeSpan.FromMilliseconds(300);
        private Roda.VirtualDesktops.DesktopPreview _picture;
        private DispatcherTimer _pictureRest;
        private RodaBarEntry _pointed;
        private FrameworkElement _pointedButton;
        private DateTime _pictureLeftAt = DateTime.MinValue;
        // 4265A: read from the first rest on a button until the pointer has left the bar and the picture
        private MediaSessions _media;
        private DispatcherTimer _pictureStay;
#endif

        private void Entry_MouseEnter(object sender, MouseEventArgs e)
        {
#if !RODAPE
            var button = (FrameworkElement)sender;
            var entry = EntryOf(sender);
            if (entry == null || _dragging) return;
            ToolTipService.SetIsEnabled(button, false);   // the picture's words stand in for the text
            _pictureStay?.Stop();
            _pointed = entry;
            _pointedButton = button;
            if (_media == null)
            {
                _media = new MediaSessions();
                _media.Changed += _ => Dispatcher.BeginInvoke(new Action(ShowPlayer));
            }
            // 3261A: a rest before the first picture, then it follows the pointer from button to button
            if (_picture?.IsVisible == true || DateTime.Now - _pictureLeftAt < PictureFollow) { ShowPicture(); return; }
            if (_pictureRest == null)
            {
                _pictureRest = new DispatcherTimer { Interval = PictureRest };
                _pictureRest.Tick += (s, a) => ShowPicture();
            }
            _pictureRest.Stop();
            _pictureRest.Start();
#endif
        }

        private void Entry_MouseLeave(object sender, MouseEventArgs e)
        {
#if !RODAPE
            if (_picture?.IsVisible == true) _pictureLeftAt = DateTime.Now;
            // 4265A: with a player's buttons on it, the picture stays while the pointer moves over to it
            if (_picture?.IsVisible == true && _picture.ShowsPlayer) LeavePictureSoon();
            else HidePicture();
#endif
        }

#if !RODAPE
        private void ShowPicture()
        {
            _pictureRest?.Stop();
            if (_pointed == null || !_pointedButton.IsVisible) return;
            try
            {
                if (_picture == null)
                {
                    _picture = new Roda.VirtualDesktops.DesktopPreview();
                    _picture.MouseLeave += (s, a) => LeavePictureSoon();
                    _picture.IsVisibleChanged += (s, a) => HideOrStay();
                    _picture.PlayerPressed += (appId, what) => _media?.Send(appId, what);
                }
                Point at = _pointedButton.PointToScreen(new Point());
                Point end = _pointedButton.PointToScreen(new Point(_pointedButton.ActualWidth, _pointedButton.ActualHeight));
                _picture.ShowAbove(new Rect(at, end), _pointed.Handle, _pointed.DisplayTitle, $"{_pointed.FileName} · {_pointed.StateText}",
                    (Brush)FindResource("MenuBarBackground"), (Brush)FindResource("RodaBarText"), (Brush)FindResource("RodaBarLine"),
                    below: AppBarEdge == AppBarEdge.Top, media: PlayerOf(_pointed));
            }
            catch (Exception ex) { ShellLogger.Warning("RodaBar: picture: " + ex.Message); }
        }

        private MediaSession PlayerOf(RodaBarEntry entry) =>
            _media == null ? null : MediaSession.OfWindow(_media.Snapshot, entry.Window?.AppUserModelID, entry.ExePath);

        private void ShowPlayer()
        {
            if (_pointed == null || _picture?.IsVisible != true) return;
            MediaSession player = PlayerOf(_pointed);
            if (player != null == _picture.ShowsPlayer) _picture.ShowPlayer(player);
            else ShowPicture();   // the buttons came or went: the box gets another height
        }

        private void LeavePictureSoon()
        {
            if (_pictureStay == null)
            {
                _pictureStay = new DispatcherTimer { Interval = PictureFollow };
                _pictureStay.Tick += (s, a) => { _pictureStay.Stop(); if (!_picture.IsMouseOver) HidePicture(); };
            }
            _pictureStay.Stop();
            _pictureStay.Start();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_picture?.IsVisible != true) StopMedia();
        }

        private void StopMedia()
        {
            _media?.Dispose();
            _media = null;
        }

        private void HidePicture()
        {
            _pictureRest?.Stop();
            _pictureStay?.Stop();
            _pointed = null;
            _picture?.HidePicture();
            if (!IsMouseOver) StopMedia();
        }
#endif
        #endregion

        #region Dragging over a button (869)
        // A drag that rests on a button brings that window forward (RetroBar's DelayedActivationHandler); resting on Show
        // desktop shows the desktop. Nothing can be dropped on the bar, so the cursor shows "no".
        private static readonly TimeSpan DragRest = TimeSpan.FromMilliseconds(500);
        private DispatcherTimer _dragTimer;
        private object _dragOver;
        private Action _dragThen;

        private void RestOn(object target, Action then)
        {
            if (ReferenceEquals(_dragOver, target)) return;   // counting already, or done
            _dragOver = target;
            _dragThen = then;
            if (_dragTimer == null)
            {
                _dragTimer = new DispatcherTimer { Interval = DragRest };
                _dragTimer.Tick += (s, a) => { _dragTimer.Stop(); _dragThen?.Invoke(); };
            }
            _dragTimer.Stop();
            _dragTimer.Start();
        }

        // also raised when the drag moves between a button's own parts; the next DragOver then starts the rest again
        private void DragEnded(object sender, DragEventArgs e)
        {
            _dragTimer?.Stop();
            _dragOver = null;
        }

        private void Entry_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            var entry = EntryOf(sender);
            if (entry != null) RestOn(entry, () => { Activate(entry); QueueRefresh(); });
        }

        private void ShowDesktop_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            RestOn(sender, () => { if (_hiddenByShowDesktop.Count == 0) ToggleShowDesktop(this); });
        }
        #endregion

        /// <summary>903: Win+1 to Win+9 act on the Nth button of the main screen's bar. Called on the UI thread.</summary>
        public static void PressNumber(int number, bool shift)
        {
            var bar = Bars.FirstOrDefault(b => b.Screen.Primary) ?? Bars.FirstOrDefault();
            if (bar == null) return;
            bar.PeekDuringAutoHide();
            bool inFront = number >= 1 && number <= bar._entries.Count && bar._entries[number - 1].State == RodaBarState.Active;
            WindowNumberAction action = WindowNumberKeys.Decide(number, bar._entries.Count, inFront, shift);
            if (action == WindowNumberAction.Nothing) return;
            RodaBarEntry entry = bar._entries[number - 1];
            switch (action)
            {
                case WindowNumberAction.NewCopy: RunAsAdministrator.StartNewCopy(entry.ExePath); break;
                case WindowNumberAction.Minimise: if (RodaBarNative.CanMinimize(entry.Handle)) RodaBarNative.Minimize(entry.Handle); break;
                default: bar.Activate(entry); break;
            }
            bar.QueueRefresh();
        }

        private void ListRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
            listPopup.IsOpen = false;
            Activate(entry);
            QueueRefresh();
        }

        private void Activate(RodaBarEntry entry)
        {
#if !RODAPE
            // 2199A: a window on another desktop: go to that desktop first
            var desktops = Roda.VirtualDesktops.DesktopService.Instance;
            if (desktops != null && entry.DesktopNumber > 0)
            {
                desktops.GoToWindow(entry.Handle, () => ActivateHere(entry));
                return;
            }
#endif
            ActivateHere(entry);
        }

        private void ActivateHere(RodaBarEntry entry)
        {
            entry.AttentionLatched = false;
            if (Roda.Interop.DockedWindows.Show(entry.Handle)) return;   // an Android app docked in the program panel: the panel opens on it (2664C)
            if (entry.Window != null)
            {
                try
                {
                    entry.Window.BringToFront();
                    if (RodaBarNative.GetForegroundWindow() == entry.Handle) return;
                }
                catch { }
            }
            RodaBarNative.BringToFront(entry.Handle);
        }

        private void EntryClose_Click(object sender, RoutedEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
            RodaBarNative.Close(entry.Handle);
            QueueRefresh();
        }

        /// <summary>3010A (13 Dec 2026): "Window bar settings..." on the bar's own right-click (a window's entry has its
        /// own menu); set by TaskbarWindowService.</summary>
        public Action OpenSettings { get; set; }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonUp(e);
            if (e.Handled || OpenSettings == null) return;
            e.Handled = true;
            var menu = new ContextMenu();
            var settings = new MenuItem { Header = "Window bar settings..." };
            settings.Click += (s, a) => OpenSettings();
            menu.Items.Add(settings);
            Open(menu);
        }

        private void Open(ContextMenu menu)
        {
            _menu = menu;
            menu.Placement = PlacementMode.MousePoint;
            menu.Closed += (s, e) => HideOrStay();
            MenuKeyboard.Take(this);
            menu.IsOpen = true;
            HideOrStay();
        }

        private void Entry_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
#if !RODAPE
            HidePicture();
#endif

            bool iconic = RodaBarNative.IsIconic(entry.Handle);
            bool zoomed = RodaBarNative.IsZoomed(entry.Handle);
            var menu = new ContextMenu();
            menu.Items.Add(MenuEntry("Bring to front", "IconFront", true, () => Activate(entry)));
            menu.Items.Add(MenuEntry("Minimise", "IconMinimize", !iconic && RodaBarNative.CanMinimize(entry.Handle), () => RodaBarNative.Minimize(entry.Handle)));
            menu.Items.Add(MenuEntry("Maximise", "IconMaximize", !zoomed || iconic, () => RodaBarNative.Maximize(entry.Handle)));
            menu.Items.Add(MenuEntry("Restore", "IconRestore", iconic || zoomed, () => RodaBarNative.Restore(entry.Handle)));
            // 871: as on the window's own system menu, not for a maximised window. Started once the menu has closed, so
            // the focus going back from the menu does not end the move at once.
            menu.Items.Add(MenuEntry("Move", "IconMove", !zoomed, () => AfterMenu(() => RodaBarNative.StartMove(entry.Handle))));
            menu.Items.Add(MenuEntry("Size", "IconSize", !zoomed && RodaBarNative.CanSize(entry.Handle),
                () => AfterMenu(() => RodaBarNative.StartSize(entry.Handle))));
            bool onTop = RodaBarNative.IsTopmost(entry.Handle);
            menu.Items.Add(MenuEntry(onTop ? "Stop keeping on top" : "Keep on top", Roda.Common.IconSets.Key(onTop ? Roda.Common.IconSets.PinIn : Roda.Common.IconSets.PinOut), true, () => SetKeepOnTop(entry, !onTop)));
#if !RODAPE
            // 4264A: a small live copy of the window stays above the others (the picture is the desktop build's, as the hover picture is)
            if (Roda.VirtualDesktops.KeepInSight.CanKeep(entry.Handle))
            {
                bool kept = Roda.VirtualDesktops.KeepInSight.IsKept(entry.Handle);
                menu.Items.Add(MenuEntry(kept ? "Stop keeping in sight" : "Keep in sight", "IconSight", true,
                    () => { if (kept) Roda.VirtualDesktops.KeepInSight.Stop(); else Roda.VirtualDesktops.KeepInSight.Keep(entry.Handle, GoToKept); }));
            }
            // 2200A, 2201A: the program panel no longer lists open programs, so its desktop lines are here (the menu bar's front-program menu has the same)
            var desktopLines = Roda.VirtualDesktops.DesktopMenuLines.Build(entry.Handle, entry.ProgramName);
            if (desktopLines.Count > 0) menu.Items.Add(new Separator());
            foreach (object line in desktopLines) menu.Items.Add(line);
#endif
            menu.Items.Add(new Separator());
            // Roda addition (12 Dec 2026): a new copy as administrator (Windows asks; also Ctrl+Shift+click, 868)
            menu.Items.Add(MenuEntry("Start a new copy as administrator", "IconApp", RunAsAdministrator.CanRun(entry.ExePath),
                () => RunAsAdministrator.Start(entry.ExePath)));
            // 871 3963A: the words of the Tasks window, where "End task" asks the program first. Close stays nearest the pointer.
            var doubleLine = new Separator();
            doubleLine.SetResourceReference(StyleProperty, "RodaMenuDoubleLine");
            menu.Items.Add(doubleLine);
            MenuItem end = MenuEntry("End now", "IconEndTask", RodaBarNative.CanEndNow(entry.Handle, entry.ExePath), () => EndNow(entry));
            end.InputGestureText = AutoTranslate.Text("Unsaved work is lost");
            menu.Items.Add(end);
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Close", "IconClose", true, () => RodaBarNative.Close(entry.Handle)));
            // 2596A: the program panel's "Close all N windows" came here; each window gets the same close message as Close, so a program may still ask about saving
            List<RodaBarEntry> ofProgram = Bars.SelectMany(b => b._entries).DistinctBy(e => e.Handle).Where(e => SameProgram(e, entry)).ToList();
            if (ofProgram.Count > 1)
                menu.Items.Add(MenuEntry($"Close all {ofProgram.Count} windows", "IconClose", true, () => { foreach (RodaBarEntry e in ofProgram) RodaBarNative.Close(e.Handle); }));
            Open(menu);
        }

        private static bool SameProgram(RodaBarEntry a, RodaBarEntry b)
        {
            string idA = a.Window?.AppUserModelID, idB = b.Window?.AppUserModelID;
            if (!string.IsNullOrEmpty(idA) && !string.IsNullOrEmpty(idB)) return string.Equals(idA, idB, StringComparison.OrdinalIgnoreCase);
            return !string.IsNullOrEmpty(a.ExePath) && string.Equals(a.ExePath, b.ExePath, StringComparison.OrdinalIgnoreCase);
        }

        private void AfterMenu(Action action) =>
            Dispatcher.BeginInvoke(action, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

#if !RODAPE
        /// <summary>4264A: a click on the copy of a window kept in sight does what a click on its button does. The button is
        /// looked up when the click comes, so a bar made anew since (a screen came or went) does not matter. The bars list
        /// the windows of the desktop shown, so a window on another desktop has none here: go to its desktop first.</summary>
        private static void GoToKept(IntPtr window)
        {
            RodaBar bar = Bars.FirstOrDefault(b => b._entries.Any(e => e.Handle == window));
            RodaBarEntry entry = bar?._entries.FirstOrDefault(e => e.Handle == window);
            if (entry == null)
            {
                var desktops = Roda.VirtualDesktops.DesktopService.Instance;
                if (desktops != null) desktops.GoToWindow(window, () => RodaBarNative.BringToFront(window));
                else RodaBarNative.BringToFront(window);
                return;
            }
            bar.Activate(entry);
            bar.QueueRefresh();
        }
#endif

        private static void EndNow(RodaBarEntry entry)
        {
            uint pid = RodaBarNative.GetProcessId(entry.Handle);
            RunningTask task = TaskList.Take().Find(t => t.Pid == pid);
            if (task == null || TaskActions.EndNow(task, false) != EndResult.Denied) return;   // null: it ended while the menu was open
            RodaMessage.ShowOkCancel(AutoTranslate.Text("Windows would not let Roda end this task. Try as administrator?"), AutoTranslate.Text("End now"),
                RodaMessageImage.Warning, AutoTranslate.Text("Try as administrator"), null,
                answer => { if (answer == true) TaskActions.EndAsAdministrator(new[] { task }); });
        }

        #region Keep on top (RodaPE addition, 3 Dec 2026)
        // Roda change (3 Dec 2026, 854A): the "On top" bar button is gone; the pin is on the window's own title bar
        // (TitleBarPins.cs). This is the right-click menu's "Keep on top".
        private void SetKeepOnTop(RodaBarEntry entry, bool onTop)
        {
            if (!RodaBarNative.SetTopmost(entry.Handle, onTop))
            {
                ShellLogger.Warning($"RodaBar: Windows refused to {(onTop ? "keep" : "stop keeping")} a window of {entry.FileName} on top " +
                                    $"(error {Marshal.GetLastWin32Error()}; a program run as administrator, while Roda is not?)");
            }
            entry.IsTopmost = RodaBarNative.IsTopmost(entry.Handle);
            TitleBarPins.Update();   // the window's title-bar pin shows the new state at once
        }
        #endregion

        private MenuItem MenuEntry(string text, string iconKey, bool enabled, Action action)
        {
            var item = new MenuItem { Header = text, IsEnabled = enabled };
            // The icon follows the menu's own text colour, so it reads in a light or a dark menu theme.
            if (FindResource(iconKey) is DataTemplate drawing)   // an icon of the set (the pushpin)
            {
                var icon = new ContentControl { ContentTemplate = drawing, Width = 16, Height = 16, Focusable = false };
                icon.SetBinding(Control.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = item });
                item.Icon = icon;
            }
            else
            {
                var icon = new System.Windows.Shapes.Path
                {
                    Data = (Geometry)FindResource(iconKey),
                    Style = (Style)FindResource("RodaBarGlyph"),
                    Stroke = Brushes.Black
                };
                icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = item });
                item.Icon = icon;
            }
            item.Click += (s, e) => { action(); QueueRefresh(); };
            return item;
        }

        // The code sets these three buttons' ticks itself, from the real state, after their work (a list opened or closed, windows hidden or restored):
        // only a tick that differs from that state was taken by the user (mouse, Space or a screen reader's toggle), so only that works the button.
        private void ListToggle_Changed(object sender, RoutedEventArgs e)
        {
            if ((btnList.IsChecked == true) != listPopup.IsOpen) ListToggle_Click(sender, e);
        }

        private void ListToggle_Click(object sender, RoutedEventArgs e)
        {
            // The click that closed the popup (StaysOpen=False) must not open it again at once.
            bool justClosed = DateTime.Now - _popupClosedAt < TimeSpan.FromMilliseconds(300);
            if (listPopup.IsOpen || justClosed)
            {
                listPopup.IsOpen = false;
            }
            else
            {
                switchPopup.IsOpen = false;
                MenuKeyboard.Take(this);
                Refresh();
                listPopup.IsOpen = true;
            }
            btnList.IsChecked = listPopup.IsOpen;
        }

        /// <summary>Roda addition (12 Dec 2026, 2789C): the status panel's rail has Window list in its corner; it opens
        /// the primary screen's bar's list just left of the rail, level with the pointer, so the list never lies under the
        /// rail. Called on the UI thread; false when no bar is open.</summary>
        public static bool ToggleWindowList()
        {
            var bar = Bars.FirstOrDefault(b => b.Screen.Primary) ?? Bars.FirstOrDefault();
            if (bar == null) return false;
            // The press on the rail's button closed the open list (an outside click); the click, which arrives through
            // the command a moment later, must not open it again.
            if (DateTime.Now - bar._popupClosedAt < TimeSpan.FromSeconds(1)) return true;
            // 13 Dec 2026: the open rail stands the panel's width from the edge; the list is wider than the content, so it
            // opens left of the rail either way
            double railEdge = StatusColumn.OnLeft
                ? bar.Screen.Bounds.Left / bar.DpiScale + (StatusColumn.IsOpen ? StatusColumn.PanelWidth : StatusColumn.RailWidth)
                : bar.Screen.Bounds.Right / bar.DpiScale - (StatusColumn.IsOpen ? StatusColumn.PanelWidth : StatusColumn.RailWidth);
            double y = System.Windows.Forms.Control.MousePosition.Y / bar.DpiScale;
            bar.listPopup.PlacementTarget = null;
            bar.listPopup.Placement = StatusColumn.OnLeft ? PlacementMode.Right : PlacementMode.Left;
            bar.listPopup.PlacementRectangle = new Rect(railEdge, y, 0, 0);
            bar.ListToggle_Click(bar, null);
            return true;
        }

        private void ListPopup_Closed(object sender, EventArgs e)
        {
            _popupClosedAt = DateTime.Now;
            btnList.IsChecked = false;
        }

        private void SwitchToggle_Changed(object sender, RoutedEventArgs e)
        {
            if ((btnSwitch.IsChecked == true) != switchPopup.IsOpen) SwitchToggle_Click(sender, e);
        }

        /// <summary>Question 118 (the owner, 1 Dec: "a"): the Switch overlay, opened by its button only. Alt+Tab is left
        /// to Windows; taking it over would need a keyboard hook in the shell ("later, when we do a fullscale Roda").</summary>
        private void SwitchToggle_Click(object sender, RoutedEventArgs e)
        {
            bool justClosed = DateTime.Now - _switchClosedAt < TimeSpan.FromMilliseconds(300);
            if (switchPopup.IsOpen || justClosed)
            {
                switchPopup.IsOpen = false;
            }
            else
            {
                listPopup.IsOpen = false;
                MenuKeyboard.Take(this);
                Refresh();
                switchPopup.IsOpen = true;
            }
            btnSwitch.IsChecked = switchPopup.IsOpen;
        }

        private void SwitchPopup_Opened(object sender, EventArgs e)
        {
            // Centre on the work area (the screen between the menu bar and this bar).
            switchPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // Roda change (2 Dec 2026, card 491): on this bar's screen (was always the main screen's work area)
            Rect area = Screen != null
                ? new Rect(Screen.WorkingArea.Left / DpiScale, Screen.WorkingArea.Top / DpiScale,
                           Screen.WorkingArea.Width / DpiScale, Screen.WorkingArea.Height / DpiScale)
                : SystemParameters.WorkArea;
            Size size = switchPanel.DesiredSize;
            switchPopup.HorizontalOffset = area.Left + Math.Max(0, (area.Width - size.Width) / 2);
            switchPopup.VerticalOffset = area.Top + Math.Max(0, (area.Height - size.Height) / 2);
        }

        private void SwitchPopup_Closed(object sender, EventArgs e)
        {
            _switchClosedAt = DateTime.Now;
            btnSwitch.IsChecked = false;
        }

        private void SwitchClose_Click(object sender, RoutedEventArgs e) => switchPopup.IsOpen = false;

        private void Tile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
            switchPopup.IsOpen = false;
            Activate(entry);
            QueueRefresh();
        }

        /// <summary>Question 119A: minimise every window; a second click brings back the same ones.</summary>
        private void ShowDesktop_Changed(object sender, RoutedEventArgs e)
        {
            if ((btnDesktop.IsChecked == true) != (_hiddenByShowDesktop.Count > 0)) ToggleShowDesktop(this);
        }

        /// <summary>Roda change (2 Dec 2026, card 499, question 452A): Win+D does what the Show-desktop button does.
        /// Called on the UI thread. Returns false when no bar is open (the taskbar is switched off).</summary>
        public static bool HasBars => Bars.Count > 0;

        public static bool ToggleShowDesktop()
        {
            var bar = Bars.FirstOrDefault(b => b.Screen.Primary) ?? Bars.FirstOrDefault();
            if (bar == null) return false;
            ToggleShowDesktop(bar);
            return true;
        }

        /// <summary>Show desktop on one screen only (16 Dec 2026, the owner: a right-click on the desktop button, "should only
        /// minimize the monitor it is on"): minimises that screen's windows, a second use brings the same ones back. Kept
        /// apart from Win+D's state. Called on the UI thread; false when no bar is open on that screen.</summary>
        public static bool IsDesktopShownOn(string screenDevice) =>
            _hiddenOnScreen.TryGetValue(screenDevice, out List<IntPtr> hidden) && hidden.Count > 0;

        public static bool ToggleShowDesktopOn(string screenDevice)
        {
            RodaBar bar = Bars.FirstOrDefault(b => b.Screen != null && b.Screen.DeviceName == screenDevice);
            if (bar == null) return false;
            if (_hiddenOnScreen.TryGetValue(screenDevice, out List<IntPtr> hidden) && hidden.Count > 0)
            {
                foreach (IntPtr h in Enumerable.Reverse(hidden))
                    if (RodaBarNative.IsWindow(h) && RodaBarNative.IsIconic(h)) RodaBarNative.Restore(h);
                hidden.Clear();
            }
            else
            {
                var minimised = new List<IntPtr>();
                foreach (IntPtr h in Bars.SelectMany(b => b._entries).Select(x => x.Handle).Distinct().ToList())
                {
                    if (RodaBarNative.IsIconic(h) || MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST) != bar.Screen.HMonitor) continue;
                    minimised.Add(h);
                    RodaBarNative.Minimize(h);
                }
                _hiddenOnScreen[screenDevice] = minimised;
            }
            foreach (var b in Bars) b.QueueRefresh();
            return true;
        }

        private static readonly Dictionary<string, List<IntPtr>> _hiddenOnScreen = new Dictionary<string, List<IntPtr>>();

        /// <summary>Card 499: one Show-desktop state for every bar. The windows are those of every bar (each bar lists
        /// only its own screen's windows since card 491), each window once.</summary>
        private static void ToggleShowDesktop(RodaBar caller)
        {
            if (_hiddenByShowDesktop.Count == 0)
            {
                _frontBeforeShowDesktop = caller._lastActive;
                foreach (IntPtr h in Bars.SelectMany(b => b._entries).Select(x => x.Handle).Distinct().ToList())
                {
                    if (!RodaBarNative.IsIconic(h))
                    {
                        _hiddenByShowDesktop.Add(h);
                        RodaBarNative.Minimize(h);
                    }
                }
            }
            else
            {
                // Restore in reverse, so the window that was in front comes back on top.
                IntPtr front = _frontBeforeShowDesktop;
                foreach (IntPtr h in Enumerable.Reverse(_hiddenByShowDesktop))
                {
                    if (RodaBarNative.IsWindow(h) && RodaBarNative.IsIconic(h)) RodaBarNative.Restore(h);
                }
                if (_hiddenByShowDesktop.Contains(front) && RodaBarNative.IsWindow(front)) RodaBarNative.BringToFront(front);
                _hiddenByShowDesktop.Clear();
            }
            foreach (var b in Bars)
            {
                b.btnDesktop.IsChecked = _hiddenByShowDesktop.Count > 0;
                b.QueueRefresh();
            }
        }
        #endregion
    }
}
