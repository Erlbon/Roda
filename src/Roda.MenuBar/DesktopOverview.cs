// Roda addition (new file, 25 Dec 2026, 4321A). Licensed under the Apache License 2.0, like the rest of this tree.
// The overview on Win+Tab when Roda is the shell: the desktops in a row on top, this desktop's windows as large live pictures
// below. The pictures are Windows' own (DwmThumbnail), those of the desktops the same as beside the desktop list. Windows
// draws them over all that the window holds, and not at all in a see-through window. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Interop;
using Roda.VirtualDesktops;
using Screen = System.Windows.Forms.Screen;

namespace Roda.MenuBar
{
    /// <summary>A window in the overview; <see cref="Picture"/> is its size in DIP, or null when Windows gives no picture of it.</summary>
    internal sealed record OverviewWindow(IntPtr Handle, string Title, Size? Picture);

    /// <summary>All of the overview but the live pictures: the boxes, their names and what the mouse and the keyboard do. The
    /// arrow keys are WPF's own.</summary>
    internal sealed class OverviewBoard : Canvas
    {
        private static readonly Size WithoutPicture = new Size(320, 200);

        private readonly List<(DesktopInfo Desktop, DecoBorder Box)> _desktops = new List<(DesktopInfo, DecoBorder)>();
        private readonly Dictionary<IntPtr, List<Image>> _icons = new Dictionary<IntPtr, List<Image>>();
        private readonly bool _canMove;
        private DecoBorder _under;   // the desktop a dragged window is over

        /// <summary>Where the desktops' pictures go; one box more than there are desktops, or none without desktops.</summary>
        public IReadOnlyList<OverviewBox> DesktopBoxes { get; }
        public IReadOnlyList<OverviewBox> WindowBoxes { get; }

        public event Action<DesktopInfo> DesktopPicked;
        public event Action NewDesktop;
        public event Action<IntPtr> WindowPicked;
        public event Action<IntPtr, DesktopInfo> WindowMoved;
        /// <summary>A window is dragged to this point, or let go (null).</summary>
        public event Action<IntPtr, Point?> WindowDragged;
        public event Action PressedBeside;

        /// <param name="blocked">Why no desktop can be made and no window moved, or null.</param>
        public OverviewBoard(Size size, double screenRatio, IReadOnlyList<DesktopInfo> desktops, IReadOnlyList<OverviewWindow> windows, string blocked)
        {
            _canMove = blocked == null;
            Width = size.Width;
            Height = size.Height;
            SetResourceReference(BackgroundProperty, "RodaBarPanel");
            MouseLeftButtonUp += (s, e) => { if (e.OriginalSource == this) PressedBeside?.Invoke(); };

            DesktopBoxes = desktops.Count == 0 ? new List<OverviewBox>() : OverviewLayout.Desktops(size, desktops.Count, screenRatio);
            for (int i = 0; i < desktops.Count; i++) AddDesktop(desktops[i], DesktopBoxes[i]);
            if (desktops.Count > 0) AddNew(DesktopBoxes[^1], blocked);

            Rect below = OverviewLayout.Below(size, DesktopBoxes);
            WindowBoxes = OverviewLayout.Windows(below, windows.Select(w => w.Picture ?? WithoutPicture).ToList());
            for (int i = 0; i < windows.Count; i++) AddWindow(windows[i], WindowBoxes[i]);
            if (windows.Count == 0)
            {
                var none = new TextBlock { Text = "No windows on this desktop.", FontSize = RodaFonts.LargeSize, Width = below.Width, TextAlignment = TextAlignment.Center, IsHitTestVisible = false };
                SetLeft(none, below.Left);
                SetTop(none, below.Top + below.Height / 2);
                Children.Add(none);
            }
        }

        /// <summary>The window in front has the keyboard at first, or the desktop you are on when there is none.</summary>
        public void TakeKeyboard()
        {
            var first = Children.OfType<DecoBorder>().Skip(DesktopBoxes.Count).FirstOrDefault() ?? _desktops.FirstOrDefault(d => d.Desktop.IsCurrent).Box;
            first?.Focus();
        }

        public void SetIcon(IntPtr window, ImageSource icon)
        {
            foreach (Image place in _icons[window]) place.Source = icon;
        }

        private void AddDesktop(DesktopInfo desktop, OverviewBox at)
        {
            var name = new TextBlock
            {
                Text = desktop.DisplayName, FontSize = RodaFonts.MediumSize, FontWeight = desktop.IsCurrent ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 4, 4),
            };
            AutoTranslate.SetKeep(name, true);
            DecoBorder box = Box(at, name, desktop.DisplayName, desktop.IsCurrent, () => DesktopPicked?.Invoke(desktop));
            if (desktop.IsCurrent) AutomationProperties.SetItemStatus(box, AutoTranslate.Text("Selected"));
            _desktops.Add((desktop, box));
        }

        private void AddNew(OverviewBox at, string blocked)
        {
            var plus = new Path
            {
                Data = Geometry.Parse("M6,1 V11 M1,6 H11"), Stretch = Stretch.Uniform, StrokeThickness = 2, Width = 22, Height = 22,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            plus.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            DecoBorder box = Box(at, plus, AutoTranslate.Text("New desktop"), false, () => NewDesktop?.Invoke());
            box.ToolTip = blocked ?? "New desktop";
            box.IsEnabled = blocked == null;
            if (blocked == null) return;
            box.Opacity = IconFrame.DisabledOpacity;
            ToolTipService.SetShowOnDisabled(box, true);
        }

        private void AddWindow(OverviewWindow window, OverviewBox at)
        {
            var title = new TextBlock { Text = window.Title, FontSize = RodaFonts.MediumSize, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            AutoTranslate.SetKeep(title, true);
            var icon = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) };
            var head = new DockPanel { Height = OverviewLayout.TitleHeight, Margin = new Thickness(OverviewLayout.Inset, 3, OverviewLayout.Inset, 0), VerticalAlignment = VerticalAlignment.Top, Children = { icon, title } };
            var content = new Grid { Children = { head } };
            _icons[window.Handle] = new List<Image> { icon };
            if (window.Picture == null)
            {
                var large = new Image { Width = 48, Height = 48, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                content.Children.Add(large);
                _icons[window.Handle].Add(large);
            }
            Box(at, content, window.Title, false, () => WindowPicked?.Invoke(window.Handle), window.Handle);
        }

        private DecoBorder Box(OverviewBox at, UIElement content, string name, bool here, Action act, IntPtr window = default)
        {
            var box = new DecoBorder { Width = at.Box.Width, Height = at.Box.Height, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Child = content };
            SetLeft(box, at.Box.Left);
            SetTop(box, at.Box.Top);
            AutomationProperties.SetName(box, name);
            IconFrame.MakeFocusable(box, act);
            box.SetResourceReference(FocusVisualStyleProperty, "RodaKeyFocus");   // the desktop you are on has the accent's border already
            box.Tag = here;
            Paint(box);
            box.MouseEnter += (s, e) => Paint(box);
            box.MouseLeave += (s, e) => Paint(box);
            box.IsKeyboardFocusedChanged += (s, e) => Paint(box);
            Pressed(box, act, window);
            Children.Add(box);
            return box;
        }

        private void Paint(DecoBorder box)
        {
            bool keyboard = box.IsKeyboardFocused, pointed = box.IsMouseOver || box == _under;
            box.SetResourceReference(Border.BackgroundProperty, keyboard ? "RodaBarActive" : pointed ? "MenuHeaderButtonRaised" : "RodaBarRise");
            box.SetResourceReference(Border.BorderBrushProperty, keyboard || box == _under ? "RodaBarAmber" : pointed ? "RodaBarHoverLine" : (bool)box.Tag ? "RodaAccent" : "RodaBarLine");
        }

        /// <summary>A press is a click until it moves further than Windows' own drag distance; then a window goes along.</summary>
        private void Pressed(DecoBorder box, Action act, IntPtr window)
        {
            Point? down = null;
            bool dragging = false;
            box.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                down = e.GetPosition(this);
                box.CaptureMouse();
            };
            box.MouseMove += (s, e) =>
            {
                if (down is not Point from || window == default || !_canMove) return;
                Point now = e.GetPosition(this);
                dragging |= KeepInSightLayout.IsDrag(from, now, new Size(SystemParameters.MinimumHorizontalDragDistance, SystemParameters.MinimumVerticalDragDistance));
                if (!dragging) return;
                box.Cursor = Cursors.SizeAll;
                Under(DesktopAt(now).Box);
                WindowDragged?.Invoke(window, now);
            };
            box.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (down == null) return;
                bool moved = dragging;
                DesktopInfo to = DesktopAt(e.GetPosition(this)).Desktop;
                box.ReleaseMouseCapture();
                if (!moved && new Rect(box.RenderSize).Contains(e.GetPosition(box))) act();
                if (moved && to is { IsCurrent: false }) WindowMoved?.Invoke(window, to);
            };
            box.LostMouseCapture += (s, e) =>
            {
                bool moved = dragging;
                down = null;
                dragging = false;
                if (!moved) return;
                box.Cursor = Cursors.Hand;
                Under(null);
                WindowDragged?.Invoke(window, null);
            };
        }

        private (DesktopInfo Desktop, DecoBorder Box) DesktopAt(Point at) =>
            _desktops.FirstOrDefault(d => new Rect(GetLeft(d.Box), GetTop(d.Box), d.Box.Width, d.Box.Height).Contains(at));

        private void Under(DecoBorder box)
        {
            if (box == _under) return;
            DecoBorder before = _under;
            _under = box;
            if (before != null) Paint(before);
            if (box != null) Paint(box);
        }
    }

    /// <summary>The overview's window: it covers the screen between the bars and closes when it is no longer in front. The screen is
    /// the one the pointer is on, as for the power tools menu, or the one whose desktop button opened it.</summary>
    internal sealed class DesktopOverview : Window
    {
        private static DesktopOverview _open;

        private readonly Screen _screen;
        private readonly DesktopService _service = DesktopService.Start();
        private readonly IntPtr _before = MenuKeyboard.WindowInUse;
        private readonly IntPtr _hwnd;
        private readonly List<IntPtr> _desktopThumbs = new List<IntPtr>();
        private readonly Dictionary<IntPtr, IntPtr> _windowThumbs = new Dictionary<IntPtr, IntPtr>();
        private readonly Dictionary<IntPtr, ImageSource> _icons = new Dictionary<IntPtr, ImageSource>();
        private List<OverviewWindow> _windows;
        private OverviewBoard _board;
        private IntPtr _dragged;
        private bool _closing, _reading, _again;

        /// <summary>Opens the overview, or closes it when it is open.</summary>
        /// <param name="device">The screen it is asked for on, or null for the one the pointer is on.</param>
        public static void Toggle(string device)
        {
            if (_open != null) { _open.Dismiss(); return; }
            OrClose(() =>
            {
                _open = new DesktopOverview(Screen.AllScreens.FirstOrDefault(s => s.DeviceName == device) ?? Screen.FromPoint(System.Windows.Forms.Cursor.Position));
                _open.Open();
            });
        }

        /// <summary>A screen or a desktop can go while it is read: then the overview closes, and the next Win+Tab opens a new one.</summary>
        private static void OrClose(Action draw)
        {
            try { draw(); }
            catch (Exception ex)
            {
                ShellLogger.Error("Overview: closed, it could not be drawn", ex);
                _open?.CloseOnce();
            }
        }

        private DesktopOverview(Screen screen)
        {
            _screen = screen;
            Title = "Task View";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ShowInTaskbar = false;
            Topmost = true;
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SetResourceReference(ForegroundProperty, "RodaBarText");
            _hwnd = new WindowInteropHelper(this).EnsureHandle();
            WindowInterop.SetWindowLongPtr(_hwnd, WindowInterop.GWL_EXSTYLE, new IntPtr(WindowInterop.GetWindowLongPtr(_hwnd, WindowInterop.GWL_EXSTYLE).ToInt64() | WindowInterop.WS_EX_TOOLWINDOW));
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;
                Dismiss();
            };
            Closing += (s, e) => _closing = true;
        }

        private void Open()
        {
            // onto that screen first, hidden: its scaling decides the size in pixels, and WPF changes the size with it
            Place();
            Place();
            Build();
            _service.Changed += OnChanged;
            ScreenDesktops.Changed += OnChanged;
            SystemEvents.DisplaySettingsChanged += OnScreensChanged;
            Deactivated += (s, e) => CloseUnlessInFront();
            Show();
            Place();   // WPF puts a window where it thinks best when it shows it
            // as for the Programs menu: Windows gives the foreground only to the process behind the latest input, and the Win key
            // may have been let go in another program since. A key no keyboard has
            keybd_event(0xFF, 0, 0, IntPtr.Zero);
            keybd_event(0xFF, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
            Activate();
            _board.TakeKeyboard();
            CloseUnlessInFront();   // refused the foreground, it would lie over everything and hear no key
        }

        /// <summary>Later: closing inside the click that took the keyboard would cancel that click.</summary>
        private void CloseUnlessInFront() => Dispatcher.BeginInvoke(new Action(() => { if (!IsActive) CloseOnce(); }), DispatcherPriority.ApplicationIdle);

        private void Place()
        {
            System.Drawing.Rectangle area = _screen.WorkingArea;
            SetWindowPos(_hwnd, HWND_TOPMOST, area.X, area.Y, area.Width, area.Height, SWP_NOACTIVATE);
        }

        private double Scale => GetDpiForWindow(_hwnd) / 96.0;

        private void OnChanged(object sender, EventArgs e) => Rebuild();

        private void Rebuild() => OrClose(() => IconFrame.KeepKeyboard(this, Build));

        private void OnScreensChanged(object sender, EventArgs e) => CloseOnce();

        protected override void OnClosed(EventArgs e)
        {
            _open = null;
            _service.Changed -= OnChanged;
            ScreenDesktops.Changed -= OnChanged;
            SystemEvents.DisplaySettingsChanged -= OnScreensChanged;
            Clear();
            base.OnClosed(e);
        }

        private void CloseOnce()
        {
            if (!_closing) Close();
        }

        /// <summary>Closes it without a choice: the window that had the keyboard gets it back, unless it was moved away.</summary>
        private void Dismiss()
        {
            // never Roda's own desktop: it would come in front of every window
            if (_before != TheDesktop.Own && !WindowInterop.IsCloaked(_before)) SetForegroundWindow(_before);
            CloseOnce();
        }

        // ---- what it shows ----

        /// <summary>The screen has desktops of its own (2340A); else it shows Windows'.</summary>
        private bool Own => ScreenDesktops.Current?.RowFor(_screen.DeviceName) != null;

        private void Build()
        {
            // a call to Windows' desktops lets a change of them in while it waits (the freeze of 13 Dec 2026): that one is read after
            if (_reading) { _again = true; return; }
            List<(DesktopInfo Desktop, IReadOnlyList<IntPtr> Seen)> desktops;
            List<IntPtr> windows;
            _reading = true;
            do
            {
                _again = false;
                (desktops, windows) = Read();
            }
            while (_again);
            _reading = false;
            if (_closing) return;
            Clear();
            System.Drawing.Rectangle bounds = _screen.Bounds;
            var screen = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
            double scale = Scale;
            _windows = windows.Select(h => new OverviewWindow(h, WindowInterop.GetWindowTitle(h), PictureOf(h, scale))).ToList();
            var size = new Size(_screen.WorkingArea.Width / scale, _screen.WorkingArea.Height / scale);
            _board = new OverviewBoard(size, screen.Width / screen.Height, desktops.Select(d => d.Desktop).ToList(), _windows,
                _service.CanManage ? null : $"Not available on this Windows (build {_service.WindowsBuild}) yet");
            _board.DesktopPicked += GoTo;
            _board.NewDesktop += () => { if (Own) ScreenDesktops.Current.New(_screen.DeviceName, show: false); else _service.Create(switchTo: false); };
            _board.WindowPicked += GoTo;
            _board.WindowMoved += Move;
            _board.WindowDragged += Drag;
            _board.PressedBeside += Dismiss;
            Content = _board;

            for (int i = 0; i < desktops.Count; i++)
                _desktopThumbs.AddRange(DesktopPreview.DrawDesktop(_hwnd, Pixels(_board.DesktopBoxes[i].Picture), screen, desktops[i].Seen));
            for (int i = 0; i < _windows.Count; i++) ShowPicture(_windows[i].Handle, _board.WindowBoxes[i].Picture);
            foreach (IntPtr h in windows) SetIcon(h);
        }

        /// <summary>This screen's desktops, each with the windows a picture of it is made of, and the windows of the one shown.</summary>
        private (List<(DesktopInfo, IReadOnlyList<IntPtr>)> Desktops, List<IntPtr> Windows) Read()
        {
            if (Own)
            {
                IReadOnlyList<ScreenDesktopLine> lines = ScreenDesktops.Current.Groups(_screen.DeviceName).First(g => g.Here).Desktops;
                return (lines.Select(l => (l.Desktop, l.Seen)).ToList(),
                    lines.First(l => l.Desktop.IsCurrent).Seen.Where(_service.IsTaskbarWindowOnAnyDesktop).ToList());
            }
            return (_service.Desktops.Select(d => (d, (IReadOnlyList<IntPtr>)_service.WindowsShownOn(d))).ToList(),
                OverviewLayout.OnDesktop(_service.WindowsOnAnyDesktop(), _service.Current?.Id, _service.DesktopOf, _service.IsOnEveryDesktop, Elsewhere));
        }

        private static bool Elsewhere(IntPtr h)
        {
            Screen screen = Screen.FromHandle(h);
            // a room on the main screen is one of these desktops itself (2353A)
            return ScreenDesktops.Current?.RowFor(screen.DeviceName) != null || (!screen.Primary && ScreenRoles.IsFeature(screen.DeviceName));
        }

        private Size? PictureOf(IntPtr h, double scale)
        {
            IntPtr thumb = DwmThumbnail.Register(_hwnd, h);
            if (thumb == IntPtr.Zero) return null;
            System.Drawing.Size size = DwmThumbnail.SourceSize(thumb);
            if (size.Width < 1 || size.Height < 1) { DwmThumbnail.Unregister(thumb); return null; }
            _windowThumbs[h] = thumb;
            return new Size(size.Width / scale, size.Height / scale);
        }

        private Rect Pixels(Rect dip)
        {
            dip.Scale(Scale, Scale);
            return dip;
        }

        private void ShowPicture(IntPtr h, Rect at)
        {
            if (_windowThumbs.TryGetValue(h, out IntPtr thumb)) DwmThumbnail.Show(thumb, DwmThumbnail.Pixels(Pixels(at)), true);
        }

        private async void SetIcon(IntPtr h)
        {
            if (!_icons.ContainsKey(h))
            {
                Task<ImageSource> read = Roda.Taskbar.RodaBar.IconOf(h);
                await Task.WhenAny(read);
                _icons[h] = read.IsCompletedSuccessfully ? read.Result : null;
            }
            // the window may have gone to another desktop while its icon was read
            if (_windows.Any(w => w.Handle == h)) _board.SetIcon(h, _icons[h]);
        }

        private void Clear()
        {
            foreach (IntPtr thumb in _desktopThumbs.Concat(_windowThumbs.Values)) DwmThumbnail.Unregister(thumb);
            _desktopThumbs.Clear();
            _windowThumbs.Clear();
        }

        // ---- what it does ----

        private void GoTo(IntPtr h)
        {
            if (!IsWindow(h)) { Rebuild(); return; }   // closed since it was drawn
            OpenWindows.GoTo(h);
            CloseOnce();
        }

        private async void GoTo(DesktopInfo desktop)
        {
            if (desktop.IsCurrent) { Dismiss(); return; }
            // it stays in front until the change is made: closed before, Windows gives the keyboard to a window of the desktop left,
            // which keeps it out of sight
            _board.IsEnabled = false;
            _service.Changed -= OnChanged;
            ScreenDesktops.Changed -= OnChanged;
            OrClose(() =>
            {
                if (Own) ScreenDesktops.Current.Show(desktop.Id, _screen.DeviceName);
                else _service.Switch(desktop);
            });
            await Task.Delay(250);   // as MenuKeyboard.HandOn: Windows finishes the change first
            OrClose(HandOn);
            CloseOnce();
        }

        /// <summary>The keyboard goes to the window on top of the desktop now shown, else to one in sight elsewhere, else to the desktop
        /// itself. A window in sight that has it already keeps it, as after a change of the screen's own desktops.</summary>
        private void HandOn()
        {
            IntPtr front = GetForegroundWindow();
            if (front != _hwnd && !WindowInterop.IsCloaked(front)) return;
            IntPtr top = Read().Windows.FirstOrDefault(h => !IsIconic(h));
            if (top != IntPtr.Zero) { OpenWindows.GoTo(top); return; }
            IntPtr under = MenuKeyboard.Under(_hwnd);
            SetForegroundWindow(under != IntPtr.Zero ? under : TheDesktop.Window);
        }

        private void Move(IntPtr h, DesktopInfo to)
        {
            if (IsWindow(h))
            {
                if (Own) { ScreenDesktops.Current.MoveWindow(h, to.Id); return; }
                _service.MoveWindow(h, to);
            }
            // the list of desktops is the same as before, so the service tells nobody
            Rebuild();
        }

        /// <summary>The picture of a dragged window goes with the pointer, as small as on a desktop, and over the others.</summary>
        private void Drag(IntPtr h, Point? to)
        {
            int i = _windows.FindIndex(w => w.Handle == h);
            if (i < 0 || !_windowThumbs.ContainsKey(h)) return;
            Rect at = _board.WindowBoxes[i].Picture;
            if (to is not Point pointer) { _dragged = IntPtr.Zero; ShowPicture(h, at); return; }
            if (_dragged != h)
            {
                // Windows draws the one asked for last on top
                DwmThumbnail.Unregister(_windowThumbs[h]);
                _windowThumbs[h] = DwmThumbnail.Register(_hwnd, h);
                _dragged = h;
            }
            Size small = DesktopPreviewLayout.Fit(at.Size, _board.DesktopBoxes[0].Picture.Size);
            ShowPicture(h, new Rect(new Point(pointer.X - small.Width / 2, pointer.Y - small.Height / 2), small));
        }

        private const uint SWP_NOACTIVATE = 0x10, KEYEVENTF_KEYUP = 2;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extraInfo);
    }
}
#endif
