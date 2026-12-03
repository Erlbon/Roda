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
using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using ManagedShell.WindowsTasks;

namespace CairoDesktop.Taskbar
{
    public partial class RodaBar : CairoAppBarWindow
    {
        public const double BarHeight = 44;          // question 120B: the height the Ianitor panel already reserves
        private const double EntryMaxWidth = 220;
        private const double EntryMinWidth = 26;     // icon only (see RodaBarEntry.ShowText); keeps ~35 windows on 1024 px
        private const double EntryMargin = 4;        // 2 left + 2 right in the template
        private static readonly TimeSpan NewRingTime = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan StartupGrace = TimeSpan.FromSeconds(3);
        // RodaPE change (2 Dec 2026, card 426): the sweep runs every second (was 500 ms) on the UI thread; a window
        // without an icon gets at most 3 native icon tries (each up to three 100 ms WM_GETICON calls), not for ever.
        private static readonly TimeSpan SweepInterval = TimeSpan.FromMilliseconds(1000);
        private const int MaxIconTries = 3;
        // when each try may run, counted from the window's first sighting (a window often sets its icon a moment late)
        private static readonly TimeSpan[] IconTryAfter = { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10) };

        private readonly ShellManager _shellManager;
        private readonly CairoDesktop.AppGrabber.IAppGrabber _appGrabber;   // card 489 (null in the PE build)
        private readonly Settings _settings;
        private readonly ObservableCollection<RodaBarEntry> _entries = new ObservableCollection<RodaBarEntry>();
        private readonly HashSet<IntPtr> _loggedSweepAdds = new HashSet<IntPtr>();
        private readonly HashSet<ApplicationWindow> _watched = new HashSet<ApplicationWindow>();
        // Roda change (2 Dec 2026, card 499): Show desktop is shared by every bar (one per screen, card 491) and by Win+D,
        // so the windows it minimised and the one that was in front are kept once, not per bar.
        private static readonly List<IntPtr> _hiddenByShowDesktop = new List<IntPtr>();
        private static readonly List<RodaBar> Bars = new List<RodaBar>();
        private readonly DispatcherTimer _timer;
        private readonly DateTime _startedAt = DateTime.Now;
        private static readonly uint OwnPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        private IntPtr _lastActive = IntPtr.Zero;
        private static IntPtr _frontBeforeShowDesktop = IntPtr.Zero;
        private DateTime _popupClosedAt = DateTime.MinValue;
        private DateTime _switchClosedAt = DateTime.MinValue;
        private bool _refreshQueued;
        private int _tick;

        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        private const uint GA_ROOTOWNER = 3;

        public RodaBar(ICairoApplication cairoApplication,
            ShellManager shellManager,
            IWindowManager windowManager,
            Settings settings,
            AppBarScreen screen,
            int modeSetting,
            CairoDesktop.AppGrabber.IAppGrabber appGrabber = null)
            // RodaPE change (2 Dec 2026, card 426): always the normal (reserved, non-auto-hide) app bar mode, setting 0.
            // RodaBar never auto-hides; the taskbar-mode setting (modeSetting) was Cairo's dock's and is ignored here.
            : base(cairoApplication, shellManager, windowManager, screen, AppBarEdge.Bottom, 0, BarHeight)
        {
            InitializeComponent();
            IsVisibleChanged += (s, e) => ShellLogger.Debug($"RodaBar: visible = {e.NewValue}");   // RodaPE (1 Dec): hidden vs hung; Debug level (card 434A)
            _shellManager = shellManager;
            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;   // Roda (3 Dec 2026, 841A, 842B): switches apply at once
            ApplyButtonNames();

            DesiredHeight = BarHeight;
            ProcessScreenChanges = !Screen.Primary && !_settings.EnableMenuBarMultiMon;

            barItems.ItemsSource = _entries;
            listItems.ItemsSource = _entries;
            switchItems.ItemsSource = _entries;
            _entries.CollectionChanged += (s, e) => { UpdateCount(); UpdateEntryWidths(); };

            if (MsWindows is INotifyCollectionChanged ncc)
            {
                ncc.CollectionChanged += TasksWindows_CollectionChanged;
            }

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = SweepInterval };
            _timer.Tick += (s, e) => Refresh();
            _timer.Start();

            Loaded += RodaBar_Loaded;
            Bars.Add(this);
#if !RODAPE
            // card 489: the pinned programs, straight from the Programs list's Quick Launch category (it tells the
            // bar itself when a pin is added, moved or removed)
            _appGrabber = appGrabber;
            if (_appGrabber?.QuickLaunch != null)
            {
                pinItems.ItemsSource = _appGrabber.QuickLaunch;
                pinItems.Visibility = Visibility.Visible;
            }
#endif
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
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = SweepInterval };
            _timer.Tick += (s, e) => Refresh();
            if (liveSweep) _timer.Start();
        }

        /// <summary>Preview only: the Switch overlay popup.</summary>
        public Popup PreviewSwitchPopup => switchPopup;

        /// <summary>Preview only: the entries, for a harness that fills them by hand.</summary>
        public ObservableCollection<RodaBarEntry> PreviewEntries => _entries;

        /// <summary>Preview only: the popup's border, so a harness can render the window list.</summary>
        public Popup PreviewListPopup => listPopup;

        #region Window setup
        private void RodaBar_Loaded(object sender, RoutedEventArgs e)
        {
            // Never take the focus, like Cairo's dock: the window in front stays the user's window.
            NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE,
                NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_NOACTIVATE);
            Refresh();
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            SetFullWidth();
        }

        private void SetFullWidth()
        {
            Left = Screen.Bounds.Left / DpiScale;
            Width = Screen.Bounds.Width / DpiScale;
        }

        public override bool UpdatePosition()
        {
            SetFullWidth();
            bool changed = base.UpdatePosition();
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
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        protected override void CustomClosing()
        {
            if (_windowManager?.IsSettingDisplays == true || AllowClose)
            {
                _timer.Stop();
                if (MsWindows is INotifyCollectionChanged ncc)
                {
                    ncc.CollectionChanged -= TasksWindows_CollectionChanged;
                }
                foreach (var w in _watched) w.PropertyChanged -= TaskWindow_PropertyChanged;
                _watched.Clear();
                Bars.Remove(this);
                if (_settings != null) _settings.PropertyChanged -= Settings_PropertyChanged;
            }
        }

        /// <summary>Popups and menus of a no-activate window only close on an outside click if it has the focus.</summary>
        private void TakeFocus() => NativeMethods.SetForegroundWindow(Handle);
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

        private void Refresh()
        {
            _refreshQueued = false;
            _tick++;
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
                        if (_watched.Add(w)) w.PropertyChanged += TaskWindow_PropertyChanged;
                        if (w.ShowInTaskbar && RodaBarNative.IsWindow(w.Handle)) msByHandle[w.Handle] = w;
                    }
                    foreach (var gone in _watched.Where(w => !msWindows.Contains(w)).ToList())
                    {
                        gone.PropertyChanged -= TaskWindow_PropertyChanged;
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
                wanted.RemoveAll(h => !ShowsWindow(h));
                var wantedSet = new HashSet<IntPtr>(wanted);

                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (!wantedSet.Contains(_entries[i].Handle)) _entries.RemoveAt(i);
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
                        IsNew = DateTime.Now - _startedAt > StartupGrace
                    };
                    _entries.Add(entry);
                    have.Add(h);
                }

                IntPtr fg = RodaBarNative.GetForegroundWindow();
                IntPtr fgRoot = fg == IntPtr.Zero ? IntPtr.Zero : GetAncestor(fg, GA_ROOTOWNER);
                bool fgIsOurs = fg == Handle || (fg != IntPtr.Zero && RodaBarNative.GetProcessId(fg) == OwnPid);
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
                        ShellLogger.Debug($"RodaBar: added a window that ManagedShell did not list: \"{RodaBarNative.GetTitle(entry.Handle)}\" ({entry.FileName})");
                    }

                    string title = RodaBarNative.GetTitle(entry.Handle);
                    if (string.IsNullOrEmpty(title) && mw != null) title = mw.Title ?? "";
                    entry.Title = title;

                    if (entry.Icon == null && mw?.Icon != null)
                    {
                        entry.Icon = mw.Icon; // ManagedShell's icon costs nothing here: always taken when it comes
                    }
                    else if (entry.Icon == null && !entry.IconLoading && entry.IconTries < MaxIconTries
                             && DateTime.Now - entry.FirstSeen >= IconTryAfter[entry.IconTries])
                    {
                        entry.IconTries++; // RodaPE change (2 Dec 2026, card 426): gives up after 3 tries
                        FetchIconInBackground(entry); // RodaPE change (2 Dec 2026, card 446): no longer on the UI thread
                    }

                    entry.State = ComputeState(entry, mw, fgIsOurs ? _lastActive : fg, fgIsOurs ? RootOf(_lastActive) : fgRoot);
                    entry.IsTopmost = RodaBarNative.IsTopmost(entry.Handle);

                    if (entry.IsNew && DateTime.Now - entry.FirstSeen > NewRingTime) entry.IsNew = false;
                }

                UpdateTopButton();

                if (_hiddenByShowDesktop.Count > 0 && _hiddenByShowDesktop.All(h => !RodaBarNative.IsWindow(h)))
                {
                    _hiddenByShowDesktop.Clear();
                }
                // card 499: every bar shows the shared Show-desktop state
                if (btnDesktop.IsChecked == true && _hiddenByShowDesktop.Count == 0) btnDesktop.IsChecked = false;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"RodaBar: refresh failed: {ex.Message}");
            }
        }

        /// <summary>RodaPE change (2 Dec 2026, card 446): the window's own icon (WM_GETICON, up to 3 x 100 ms when the
        /// program is busy) or its program file's icon (a disk read) is fetched on ManagedShell's icon thread, not on
        /// the UI thread, so the bars and menus never stand still waiting on another program. One fetch per entry at a
        /// time; the icon is frozen by RodaBarNative and set back on the UI thread.</summary>
        private void FetchIconInBackground(RodaBarEntry entry)
        {
            entry.IconLoading = true;
            IntPtr h = entry.Handle;
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                ImageSource icon = null;
                try
                {
                    icon = RodaBarNative.GetWindowIcon(h) ?? RodaBarNative.GetFileIcon(SafeExePath(h));
                }
                catch (Exception ex)
                {
                    ShellLogger.Debug($"RodaBar: icon fetch failed: {ex.Message}");
                }

                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    entry.IconLoading = false;
                    if (icon != null && entry.Icon == null) entry.Icon = icon;
                }));
            }, System.Threading.CancellationToken.None, System.Threading.Tasks.TaskCreationOptions.None,
               ManagedShell.Common.Helpers.IconHelper.IconScheduler);
        }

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
        /// <summary>Settings.RodaBarProgramText, kept to 0-2 (1, the file name, when there are no Settings).</summary>
        private int ProgramTextMode
        {
            get
            {
                int mode = _settings?.RodaBarProgramText ?? 1;
                return mode < 0 || mode > 2 ? 1 : mode;
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.ShowRodaBarButtonNames))
            {
                ApplyButtonNames();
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
            bool show = _settings?.ShowRodaBarButtonNames ?? true;
            var v = show ? Visibility.Visible : Visibility.Collapsed;
            nameDesktop.Visibility = v;
            nameList.Visibility = v;
            nameSwitch.Visibility = v;
            nameTop.Visibility = v;
            // The window count stays beside the list icon; without the name it needs less room on its left.
            txtCount.Margin = show ? new Thickness(5, 0, 0, 0) : new Thickness(4, 0, 0, 0);
        }
        #endregion

        private void UpdateCount()
        {
            txtCount.Text = "(" + _entries.Count + ")";
            txtListHead.Text = "Open windows: " + _entries.Count; // RodaPE change (2 Dec 2026, card 441): the ternary had two equal branches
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

        #region Clicks
        private static RodaBarEntry EntryOf(object sender) => (sender as FrameworkElement)?.DataContext as RodaBarEntry;

        private void Entry_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;
            // As in Windows: a click on the window in front minimises it; any other click brings it to the front.
            if (entry.State == RodaBarState.Active)
            {
                RodaBarNative.Minimize(entry.Handle);
            }
            else
            {
                Activate(entry);
            }
            QueueRefresh();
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
            entry.AttentionLatched = false;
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

        private void Entry_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            var entry = EntryOf(sender);
            if (entry == null) return;
            e.Handled = true;

            bool iconic = RodaBarNative.IsIconic(entry.Handle);
            bool zoomed = RodaBarNative.IsZoomed(entry.Handle);
            var menu = new ContextMenu();
            menu.Items.Add(MenuEntry("Bring to front", "IconFront", true, () => Activate(entry)));
            menu.Items.Add(MenuEntry("Minimise", "IconMinimize", !iconic, () => RodaBarNative.Minimize(entry.Handle)));
            menu.Items.Add(MenuEntry("Maximise", "IconMaximize", !zoomed || iconic, () => RodaBarNative.Maximize(entry.Handle)));
            menu.Items.Add(MenuEntry("Restore", "IconRestore", iconic || zoomed, () => RodaBarNative.Restore(entry.Handle)));
            bool onTop = RodaBarNative.IsTopmost(entry.Handle);
            menu.Items.Add(MenuEntry(onTop ? "Stop keeping on top" : "Keep on top", "IconPin", true, () => SetKeepOnTop(entry, !onTop)));
#if !RODAPE
            // card 489: pin this window's program (Store apps by their app id, others by their .exe)
            if (_appGrabber?.QuickLaunch != null)
            {
                menu.Items.Add(new Separator());
                var pinned = PinOf(entry);
                if (pinned != null)
                    menu.Items.Add(MenuEntry("Unpin from the bar", "IconClose", true, () => Unpin(pinned)));
                else
                    menu.Items.Add(MenuEntry("Pin to the bar", "IconFront", CanPin(entry), () => Pin(entry)));
            }
#endif
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Close", "IconClose", true, () => RodaBarNative.Close(entry.Handle)));
            menu.Placement = PlacementMode.MousePoint;
            TakeFocus();
            menu.IsOpen = true;
        }

        #region Keep on top (RodaPE addition, 3 Dec 2026)
        /// <summary>The entry of the window in front, or null (the bar never takes the focus, so this stays the
        /// user's window while they click the button).</summary>
        private RodaBarEntry FrontEntry() => _entries.FirstOrDefault(x => x.State == RodaBarState.Active);

        private void KeepOnTop_Click(object sender, RoutedEventArgs e)
        {
            var entry = FrontEntry();
            if (entry != null) SetKeepOnTop(entry, !RodaBarNative.IsTopmost(entry.Handle));
            Refresh();
        }

        private void SetKeepOnTop(RodaBarEntry entry, bool onTop)
        {
            if (!RodaBarNative.SetTopmost(entry.Handle, onTop))
            {
                ShellLogger.Warning($"RodaBar: Windows refused to {(onTop ? "keep" : "stop keeping")} \"{entry.Title}\" on top " +
                                    $"(error {Marshal.GetLastWin32Error()}; a program run as administrator, while Roda is not?)");
            }
            entry.IsTopmost = RodaBarNative.IsTopmost(entry.Handle);
            UpdateTopButton();
        }

        /// <summary>The On top button follows the window in front: lit while it is kept on top, greyed when none is in front.</summary>
        private void UpdateTopButton()
        {
            var entry = FrontEntry();
            btnTop.IsEnabled = entry != null;
            btnTop.IsChecked = entry?.IsTopmost == true;
            topGlyph.Stroke = (Brush)FindResource(btnTop.IsChecked == true ? "RodaBarAmber" : "RodaBarText");
            btnTop.ToolTip = entry == null
                ? "Keep the window in front on top of other windows. Click a window first."
                : entry.IsTopmost
                    ? $"\"{entry.Title}\" is kept on top. Click to let it go behind other windows again."
                    : $"Keep \"{entry.Title}\" on top of other windows.";
        }
        #endregion

        #region Pinned programs (card 489, question 451A)
        private static CairoDesktop.AppGrabber.ApplicationInfo PinOf(object sender) =>
            (sender as FrameworkElement)?.DataContext as CairoDesktop.AppGrabber.ApplicationInfo;

        private void Pin_Click(object sender, RoutedEventArgs e)
        {
            var app = PinOf(sender);
            if (app == null || _appGrabber == null) return;
            e.Handled = true;
            try { _appGrabber.LaunchProgram(app); }
            catch (Exception ex) { ShellLogger.Warning($"RodaBar: could not start the pinned program {app.Name}: {ex.Message}"); }
        }

        private void Pin_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            var app = PinOf(sender);
            var pins = _appGrabber?.QuickLaunch;
            if (app == null || pins == null) return;
            e.Handled = true;
            int i = pins.IndexOf(app);
            var menu = new ContextMenu();
            menu.Items.Add(MenuEntry("Start", "IconFront", true, () => _appGrabber.LaunchProgram(app)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Move left", "IconRestore", i > 0, () => MovePin(app, -1)));
            menu.Items.Add(MenuEntry("Move right", "IconRestore", i >= 0 && i < pins.Count - 1, () => MovePin(app, +1)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Unpin from the bar", "IconClose", true, () => Unpin(app)));
            menu.Placement = PlacementMode.MousePoint;
            TakeFocus();
            menu.IsOpen = true;
        }

        private void MovePin(CairoDesktop.AppGrabber.ApplicationInfo app, int step)
        {
            var pins = _appGrabber.QuickLaunch;
            int i = pins.IndexOf(app);
            int j = i + step;
            if (i < 0 || j < 0 || j >= pins.Count) return;
            pins.Move(i, j);
            _appGrabber.Save();
        }

        private void Unpin(CairoDesktop.AppGrabber.ApplicationInfo app)
        {
            if (_appGrabber.QuickLaunch.Remove(app)) _appGrabber.Save();
        }

        /// <summary>The pin of this window's program, or null.</summary>
        private CairoDesktop.AppGrabber.ApplicationInfo PinOf(RodaBarEntry entry)
        {
            var pins = _appGrabber?.QuickLaunch;
            if (pins == null) return null;
            string aumid = StoreAppId(entry);
            if (!string.IsNullOrEmpty(aumid))
                return pins.FirstOrDefault(p => p.IsStoreApp && string.Equals(p.Target, aumid, StringComparison.OrdinalIgnoreCase));
            string exe = SafeExePath(entry.Handle);
            if (string.IsNullOrEmpty(exe)) return null;
            // a shortcut's target is kept raw (it can hold %ProgramFiles% and the like)
            return pins.FirstOrDefault(p => !p.IsStoreApp && p.Target != null &&
                string.Equals(Environment.ExpandEnvironmentVariables(p.Target), exe, StringComparison.OrdinalIgnoreCase));
        }

        private bool CanPin(RodaBarEntry entry) =>
            !string.IsNullOrEmpty(StoreAppId(entry)) || File.Exists(SafeExePath(entry.Handle));

        private void Pin(RodaBarEntry entry)
        {
            try
            {
                string aumid = StoreAppId(entry);
                if (!string.IsNullOrEmpty(aumid))
                    _appGrabber.AddStoreApp(aumid, CairoDesktop.AppGrabber.AppCategoryType.QuickLaunch);
                else
                    _appGrabber.AddByPath(SafeExePath(entry.Handle), CairoDesktop.AppGrabber.AppCategoryType.QuickLaunch);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"RodaBar: could not pin \"{entry.Title}\": {ex.Message}");
            }
        }

        /// <summary>A Store app's id, from ManagedShell's window (a Store app's window belongs to ApplicationFrameHost,
        /// so its .exe would be the wrong thing to pin).</summary>
        private static string StoreAppId(RodaBarEntry entry)
        {
            try { return entry.Window != null && entry.Window.IsUWP ? entry.Window.AppUserModelID : null; }
            catch { return null; }
        }
        #endregion

        private MenuItem MenuEntry(string text, string iconKey, bool enabled, Action action)
        {
            var item = new MenuItem
            {
                Header = text,
                IsEnabled = enabled,
                Icon = new System.Windows.Shapes.Path
                {
                    Data = (Geometry)FindResource(iconKey),
                    Style = (Style)FindResource("RodaBarGlyph"),
                    Stroke = Brushes.Black
                }
            };
            // The icon follows the menu's own text colour, so it reads in a light or a dark menu theme.
            ((System.Windows.Shapes.Path)item.Icon).SetBinding(Shape.StrokeProperty,
                new System.Windows.Data.Binding("Foreground") { Source = item });
            item.Click += (s, e) => { action(); QueueRefresh(); };
            return item;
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
                TakeFocus();
                Refresh();
                listPopup.IsOpen = true;
            }
            btnList.IsChecked = listPopup.IsOpen;
        }

        private void ListPopup_Closed(object sender, EventArgs e)
        {
            _popupClosedAt = DateTime.Now;
            btnList.IsChecked = false;
        }

        /// <summary>Question 118 (Erlend, 1 Dec: "a"): the Switch overlay, opened by its button only. Alt+Tab is left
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
                TakeFocus();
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
            switchPanel.Focus();
            Keyboard.Focus(switchPanel);
        }

        private void SwitchPopup_Closed(object sender, EventArgs e)
        {
            _switchClosedAt = DateTime.Now;
            btnSwitch.IsChecked = false;
        }

        private void SwitchPanel_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                switchPopup.IsOpen = false;
                e.Handled = true;
            }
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
        private void ShowDesktop_Click(object sender, RoutedEventArgs e) => ToggleShowDesktop(this);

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
