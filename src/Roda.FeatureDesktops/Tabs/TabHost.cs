// Roda addition (17 Dec 2026, card 3708A). Licensed under the Apache License 2.0, like the rest of this tree.
// A strip of tabs with a program's own window in each: the host window owns the program's window, which has its frame
// taken off and is put on the tab area (owned windows, not SetParent, as tried on 17 Dec 2026 with Character Map and
// ScummVM). Only the active tab's window is shown. A tab may instead hold a control of Roda's own, with a button beside
// it that closes it. It knows nothing about games: a tab is a name and a process or a control.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Tabs
{
    public sealed class TabHost : Grid
    {
        private sealed class Tab
        {
            public string Name;
            public int ProcessId;
            public IntPtr Window;
            public long Style;                        // the window's own, with its frame
            public Button Button;
            public ProcessPriorityClass? Priority;   // what the program ran at before it went to the background
            public FrameworkElement Content;          // a tab of Roda's own, with no program
            public Action<bool> Background;
            public Button Closer;
        }

        private readonly StackPanel _strip = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly Border _area = new Border();   // no background: what is under it (the host's own content) stays clickable
        private readonly List<Tab> _tabs = new List<Tab>();
        private readonly Button _home;
        private readonly HashSet<int> _adding = new HashSet<int>();
        private Tab _active;
        private Window _owner;
        private Rect _placed;
        private FocusGuard _guard;

        private readonly DispatcherTimer _keepMuted = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        /// <summary>A tab's program has ended and its tab is gone; the argument is the tab's name.</summary>
        public event Action<string> TabEnded;

        /// <summary>Mutes (true) or unmutes a program by its process, for the programs in the background (3709A). Set by
        /// whoever knows the sound system; none means no muting.</summary>
        public Action<int, bool> MuteProgram { get; set; }

        /// <summary>The home tab, when there is one, is the host's own content: no program's window shows. The strip is
        /// there only while a program has a tab.</summary>
        public TabHost(string homeName = null)
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            SetRow(_area, 1);
            if (homeName != null)
            {
                _home = new Button { Content = homeName, Padding = new Thickness(14, 6, 14, 6) };
                _home.SetResourceReference(StyleProperty, "RodaSegment");
                _home.Click += (s, e) => Select(null, focus: false);
                _strip.Children.Add(_home);
            }
            _strip.Visibility = Visibility.Collapsed;
            // only as wide as its tabs, so the home content's own controls beside it stay in sight
            _strip.HorizontalAlignment = HorizontalAlignment.Left;
            _strip.SetResourceReference(BackgroundProperty, "RodaBarBack");
            Children.Add(_strip);
            Children.Add(_area);
            LayoutUpdated += (s, e) => Place();
            IsVisibleChanged += (s, e) => Place();
            // a program has no sound session until it first plays, so a program in the background is muted again every
            // 2 seconds, and the one in front unmuted
            _keepMuted.Tick += (s, e) => ApplyBackground(priority: false);
        }

        public int Count => _tabs.Count;

        /// <summary>Puts a control of Roda's own in a new tab and shows it. <paramref name="background"/> is told when
        /// another tab is in front (3709A); closing the tab disposes the control.</summary>
        public void Add(string name, FrameworkElement content, Action<bool> background)
        {
            Window owner = Window.GetWindow(this);
            if (owner == null) return;
            Hook(owner);
            var tab = new Tab { Name = name, Content = content, Background = background };
            tab.Button = SegmentButton(name, () => Select(tab, focus: true));
            AutoTranslate.SetKeep(tab.Button, true);
            tab.Closer = SegmentButton("\u2715", () => Remove(tab));
            tab.Closer.ToolTip = "Close";
            _strip.Children.Add(tab.Button);
            _strip.Children.Add(tab.Closer);
            SetRow(content, 1);
            Children.Add(content);
            _tabs.Add(tab);
            _strip.Visibility = Visibility.Visible;
            _keepMuted.Start();
            Select(tab, focus: true);
        }

        /// <summary>Shows the tab holding the control with this Tag; false when there is none.</summary>
        public bool Show(object tag)
        {
            Tab tab = _tabs.FirstOrDefault(t => t.Content != null && Equals(t.Content.Tag, tag));
            if (tab == null) return false;
            Select(tab, focus: true);
            return true;
        }

        /// <summary>True while a tab holding a control of Roda's own is in front.</summary>
        public bool ShowsContent => _active?.Content != null;

        /// <summary>The name on the tab in front; null for the home tab.</summary>
        public string ShownName => _active?.Name;

        /// <summary>Gives the tab in front the keyboard again, after a window over it has closed.</summary>
        public void FocusShown() => Select(_active, focus: true);

        /// <summary>Closes the control's tab in front, when there is one.</summary>
        public void CloseShown()
        {
            if (ShowsContent) Remove(_active);
        }

        private static Button SegmentButton(string text, Action click)
        {
            var b = new Button { Content = text, Padding = new Thickness(14, 6, 14, 6) };
            b.SetResourceReference(StyleProperty, "RodaSegment");
            b.Click += (s, e) => click();
            return b;
        }

        public bool Has(int processId) => _tabs.Any(t => t.ProcessId == processId);

        /// <summary>Back to the home tab: no program's window shows (3980A, "Back to the Games room").</summary>
        public void ShowHome() => Select(null, focus: false);

        /// <summary>Puts a running program in a new tab and shows it. Waits up to 30 seconds for the program's window.
        /// False when the program ended or never showed a window.</summary>
        public async Task<bool> AddAsync(string name, int processId, bool focus = true)
        {
            Window owner = Window.GetWindow(this);
            if (owner == null) return false;
            // a program that opens several windows is announced once for each: it gets one tab
            if (_tabs.Any(t => t.ProcessId == processId) || !_adding.Add(processId)) return false;
            IntPtr window;
            try { window = await FindWindowAsync(processId); }
            finally { _adding.Remove(processId); }
            if (window == IntPtr.Zero || _tabs.Any(t => t.ProcessId == processId)) return false;
            Hook(owner);

            long style = TabNative.Own(window, new WindowInteropHelper(owner).Handle);
            var tab = new Tab { Name = name, ProcessId = processId, Window = window, Style = style };
            tab.Button = SegmentButton(name, () => Select(tab, focus: true));
            AutoTranslate.SetKeep(tab.Button, true);
            _strip.Children.Add(tab.Button);
            _tabs.Add(tab);
            _strip.Visibility = Visibility.Visible;
            _keepMuted.Start();
            Select(tab, focus);
            Watch(tab);
            return true;
        }

        public void Select(int index)
        {
            if (index >= 0 && index < _tabs.Count) Select(_tabs[index], focus: true);
        }

        /// <summary>A tab, or null for the home tab. The program of a tab chosen on purpose gets the keyboard, so it can be
        /// played at once; nothing else takes it from a program in the background.</summary>
        private void Select(Tab tab, bool focus)
        {
            _active = tab;
            // behind the strip too, or a slice of the home content shows between it and the tab
            if (tab == null) ClearValue(BackgroundProperty);
            else SetResourceReference(BackgroundProperty, "RodaBarBack");
            Mark(_home, tab == null);
            foreach (Tab t in _tabs)
            {
                Mark(t.Button, t == tab);
                if (t.Content != null) t.Content.Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
            }
            _placed = Rect.Empty;
            Place();
            ApplyBackground(priority: true);
            if (!focus || tab == null) return;
            if (tab.Content != null) tab.Content.Focus();
            else TabNative.Focus(tab.Window);
        }

        /// <summary>3709A: a program in a background tab (any tab but the active one, all of them while the home tab shows)
        /// runs at below-normal priority and is muted; the active one runs as it did and is not muted. Nothing is
        /// suspended.</summary>
        private void ApplyBackground(bool priority)
        {
            foreach (Tab t in _tabs)
            {
                bool background = t != _active;
                if (t.Content != null)
                {
                    t.Background(background);
                    continue;
                }
                if (priority) SetPriority(t, background);
                MuteProgram?.Invoke(t.ProcessId, background);
            }
        }

        private static void SetPriority(Tab tab, bool background)
        {
            try
            {
                using Process p = Process.GetProcessById(tab.ProcessId);
                tab.Priority ??= p.PriorityClass;
                p.PriorityClass = background ? ProcessPriorityClass.BelowNormal : tab.Priority.Value;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException || ex is System.ComponentModel.Win32Exception)
            {
                // the program has ended, or is not Roda's to change
            }
        }

        private static void Mark(Button button, bool selected)
        {
            if (button == null) return;
            button.Tag = selected ? "sel" : null;
        }

        private void Hook(Window owner)
        {
            if (_owner == owner) return;
            _owner = owner;
            owner.LocationChanged += (s, e) => Place();
            owner.SizeChanged += (s, e) => Place();
            owner.StateChanged += (s, e) => { _placed = Rect.Empty; Place(); };
            _guard = new FocusGuard(() => Showing && _active != null ? (_active.Window, _active.ProcessId) : (IntPtr.Zero, 0));
            owner.Closed += (s, e) =>
            {
                foreach (Tab t in _tabs)
                {
                    if (t.Content != null) (t.Content as IDisposable)?.Dispose();
                    else GiveBack(t);
                }
                _tabs.Clear();
                _keepMuted.Stop();
                _guard.Dispose();
            };
        }

        /// <summary>3981A: the host goes and the program runs on (Roda quits, or the room is given up): its window is an
        /// ordinary one again, in sight, and it runs and sounds as before.</summary>
        private void GiveBack(Tab tab)
        {
            SetPriority(tab, background: false);
            MuteProgram?.Invoke(tab.ProcessId, false);
            TabNative.GiveBack(tab.Window, tab.Style);
        }

        private bool Showing => _owner != null && IsVisible && _owner.WindowState != WindowState.Minimized && _area.ActualWidth > 0;

        /// <summary>The active tab's window on the tab area, every other window hidden; all hidden while the host is not
        /// showing or its window is minimised.</summary>
        private void Place()
        {
            bool showing = Showing;
            Rect area = Rect.Empty;
            if (showing)
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(this);
                Point top = _area.PointToScreen(new Point(0, 0));
                area = new Rect(top.X, top.Y, _area.ActualWidth * dpi.DpiScaleX, _area.ActualHeight * dpi.DpiScaleY);
            }
            if (area == _placed) return;
            _placed = area;
            foreach (Tab t in _tabs)
            {
                if (t.Content != null) continue;
                if (showing && t == _active) TabNative.Show(t.Window, area);
                else TabNative.Hide(t.Window);
            }
        }

        private void Watch(Tab tab)
        {
            try
            {
                Process p = Process.GetProcessById(tab.ProcessId);
                p.EnableRaisingEvents = true;
                p.Exited += (s, e) => Dispatcher.BeginInvoke(new Action(() => Remove(tab)));
                if (p.HasExited) Remove(tab);
            }
            catch (ArgumentException) { Remove(tab); }
        }

        private void Remove(Tab tab)
        {
            if (!_tabs.Remove(tab)) return;
            _strip.Children.Remove(tab.Button);
            if (tab.Content != null)
            {
                _strip.Children.Remove(tab.Closer);
                Children.Remove(tab.Content);
                (tab.Content as IDisposable)?.Dispose();
            }
            if (_tabs.Count == 0) { _strip.Visibility = Visibility.Collapsed; _keepMuted.Stop(); }
            if (_active == tab) Select(_tabs.Count > 0 ? _tabs[_tabs.Count - 1] : null, focus: false);
            TabEnded?.Invoke(tab.Name);
        }

        private static async Task<IntPtr> FindWindowAsync(int processId)
        {
            for (int i = 0; i < 150; i++)
            {
                IntPtr found = WindowPicker.Pick(TabNative.WindowsOf(processId));
                if (found != IntPtr.Zero) return found;
                await Task.Delay(200);
            }
            return IntPtr.Zero;
        }
    }

    internal static class TabNative
    {
        private delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }

        private const int GWLP_HWNDPARENT = -8, GWL_STYLE = -16, SW_HIDE = 0, SW_SHOWNA = 8;
        private const uint GW_OWNER = 4, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
        private const long WS_CAPTION = 0xC00000, WS_THICKFRAME = 0x40000;

        public static List<WindowInfo> WindowsOf(int processId)
        {
            var found = new List<WindowInfo>();
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != (uint)processId) return true;
                GetWindowRect(h, out RECT r);
                var cls = new System.Text.StringBuilder(256);
                GetClassName(h, cls, cls.Capacity);
                found.Add(new WindowInfo(h, IsWindowVisible(h), cls.ToString(), r.R - r.L, r.B - r.T, GetWindow(h, GW_OWNER) != IntPtr.Zero));
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>The program's window is owned by the host (it stays above it and goes with it), without a title bar or
        /// frame, so it looks part of the tab. Returns the style it had.</summary>
        public static long Own(IntPtr window, IntPtr owner)
        {
            SetWindowLongPtr(window, GWLP_HWNDPARENT, owner);
            long style = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
            SetWindowLongPtr(window, GWL_STYLE, new IntPtr(style & ~(WS_CAPTION | WS_THICKFRAME)));
            return style;
        }

        /// <summary>The window has no owner, and has the frame of <paramref name="style"/> again; it shows where it was, clear of
        /// the bars, so its title bar can be reached.</summary>
        public static void GiveBack(IntPtr window, long style)
        {
            SetWindowLongPtr(window, GWLP_HWNDPARENT, IntPtr.Zero);
            long now = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
            SetWindowLongPtr(window, GWL_STYLE, new IntPtr(now | style & (WS_CAPTION | WS_THICKFRAME)));
            GetWindowRect(window, out RECT r);
            System.Drawing.Rectangle place = System.Drawing.Rectangle.Intersect(System.Drawing.Rectangle.FromLTRB(r.L, r.T, r.R, r.B),
                System.Windows.Forms.Screen.FromHandle(window).WorkingArea);
            SetWindowPos(window, IntPtr.Zero, place.X, place.Y, place.Width, place.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            ShowWindow(window, SW_SHOWNA);
        }

        public static void Show(IntPtr window, Rect screen)
        {
            SetWindowPos(window, IntPtr.Zero, (int)Math.Round(screen.X), (int)Math.Round(screen.Y), (int)Math.Round(screen.Width),
                         (int)Math.Round(screen.Height), SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            ShowWindow(window, SW_SHOWNA);
        }

        public static void Hide(IntPtr window) => ShowWindow(window, SW_HIDE);

        public static void Focus(IntPtr window) => FocusGuard.Restore(window);   // Windows lets only the program that has the keyboard hand it on
    }
}
