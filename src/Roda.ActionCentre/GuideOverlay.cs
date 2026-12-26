// Roda addition (25 Dec 2026, 4261A, Show me where). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Rectangle = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 4261A: runs a <see cref="Guide"/>. The screen dims, a ring marks the step's real button, and a card says what to click.
    /// Every click goes through the dimmed screen, so the person presses the button itself. The button is looked up a few times
    /// a second, so the ring follows it when a bar or a menu moves, and is gone when the button is.
    /// </summary>
    public sealed class GuideOverlay
    {
        private static GuideOverlay _open;

        private readonly Guide _guide;
        private readonly GuideRun _run;
        private readonly Screen _startScreen = Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        private readonly GuideVeil _veil = new GuideVeil();
        private readonly GuideCard _card;
        private readonly Window _veilWindow, _cardWindow;
        private readonly IntPtr _veilHandle, _cardHandle;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        private UIElement _menu;
        private bool _ended;

        /// <summary>Starts the guide; one that is still showing ends.</summary>
        public static void Start(Guide guide)
        {
            _open?.End();
            _open = new GuideOverlay(guide);
        }

        private GuideOverlay(Guide guide)
        {
            _guide = guide;
            _run = new GuideRun(guide.Steps.Length);
            _card = new GuideCard(guide, by => { _run.Go(by); Look(); }, End);

            _veilWindow = Bare(_veil);
            _veilWindow.ShowActivated = false;
            _veilHandle = Native.MakeClickThrough(_veilWindow);
            _veilWindow.Show();
            _cardWindow = Bare(_card);
            _cardWindow.Owner = _veilWindow;   // always in front of the veil, and closed with it
            _cardWindow.Opacity = 0;           // until it has its place
            _cardWindow.Closed += (s, e) => End();
            _cardHandle = new WindowInteropHelper(_cardWindow).EnsureHandle();
            _cardWindow.Show();
            Look();
            Look();   // moving onto a screen with another scale resizes a window; the second look sets the size again
            _cardWindow.Opacity = 1;
            _cardWindow.Activate();

            _timer.Tick += (s, e) => Look();
            _timer.Start();
        }

        private static Window Bare(UIElement content) => new Window
        {
            Title = "Show me how", Content = content, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
            Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true
        };

        private void End()
        {
            if (_ended) return;
            _ended = true;
            _open = null;
            _timer.Stop();
            EndOnMenuClick(null);
            _veilWindow.Close();
        }

        private void Look()
        {
            List<Spot> spots = Spots(_guide.Steps.SelectMany(s => s.Names).ToHashSet());
            Spot SpotOf(int step) => _guide.Steps[step].Names
                .Select(name => spots.Where(s => s.Name == name).OrderBy(s => s.Screen.DeviceName == _startScreen.DeviceName ? 0 : 1).FirstOrDefault())
                .FirstOrDefault(s => s != null);
            _run.Look(i => SpotOf(i) != null);

            Spot at = _run.Ringed is int ringed ? SpotOf(ringed) : null;
            Screen screen = at?.Screen ?? _startScreen;
            Rectangle bounds = screen.Bounds;
            Native.PlaceTopmost(_veilHandle, bounds.X, bounds.Y, bounds.Width, bounds.Height);
            _veil.Show(at?.KeepClear, at?.Ring, bounds.Location, VisualTreeHelper.GetDpi(_veilWindow).DpiScaleX);
            if (at != null) Native.RaiseAbove(_veilHandle, new[] { at.Window });   // the ring's bar or menu came in front

            _card.Show(_run.Step, at == null, inside: _run.Ringed < _run.Step);
            double scale = at?.Scale ?? VisualTreeHelper.GetDpi(_veilWindow).DpiScaleX;
            Size dip = _card.SizeNow();
            var size = new System.Drawing.Size((int)Math.Ceiling(dip.Width * scale), (int)Math.Ceiling(dip.Height * scale));
            Rectangle place = at == null
                ? new Rectangle(bounds.X + (bounds.Width - size.Width) / 2, bounds.Y + (bounds.Height - size.Height) / 2, size.Width, size.Height)
                : GuidePlace.Card(bounds, at.KeepClear, at.Ring, size, at.Tall, (int)(16 * scale));
            Native.PlaceTopmost(_cardHandle, place.X, place.Y, place.Width, place.Height);

            EndOnMenuClick(_run.Step == _guide.Steps.Length - 1 ? at?.Menu : null);
        }

        /// <summary>A line clicked in the last step's menu is the job done: the guide goes before what the line starts comes up (a
        /// screen grab, a question).</summary>
        private void EndOnMenuClick(UIElement menu)
        {
            if (ReferenceEquals(menu, _menu)) return;
            _menu?.RemoveHandler(MenuItem.ClickEvent, (RoutedEventHandler)MenuLine_Click);
            _menu = menu;
            _menu?.AddHandler(MenuItem.ClickEvent, (RoutedEventHandler)MenuLine_Click, handledEventsToo: true);
        }

        private void MenuLine_Click(object sender, RoutedEventArgs e) => End();

        /// <summary>One named element on screen now; the rectangles are in device pixels.</summary>
        internal sealed record Spot(string Name, Rectangle Ring, Screen Screen, IntPtr Window, double Scale)
        {
            /// <summary>The open menu or flyout the element is in; null on a bar.</summary>
            public UIElement Menu { get; init; }
            /// <summary>What is not dimmed and has no card over it: the ring, or the whole of the open menu.</summary>
            public Rectangle KeepClear { get; init; }
            /// <summary>In an open menu, or on a bar that stands upright.</summary>
            public bool Tall { get; init; }
        }

        private static List<Spot> Spots(HashSet<string> names)
        {
            var found = new List<Spot>();
            // every window of Roda's, and every open menu: each has a source of its own
            foreach (HwndSource source in PresentationSource.CurrentSources.OfType<HwndSource>().Where(s => s.CheckAccess()).ToList())
                if (source.RootVisual is FrameworkElement root && Native.IsWindowVisible(source.Handle)) Collect(root, root, source.Handle, names, found);
            return found;
        }

        internal static void Collect(Visual at, FrameworkElement root, IntPtr window, HashSet<string> names, List<Spot> found)
        {
            if (at is UIElement { IsVisible: false }) return;
            if (at is FrameworkElement element && names.Contains(element.Name) && SpotOf(element, root, window) is Spot spot) found.Add(spot);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (VisualTreeHelper.GetChild(at, i) is Visual child) Collect(child, root, window, names, found);
        }

        /// <summary>Null for an element that cannot be clicked: switched off, scrolled away, or on a bar that has slid off the screen.</summary>
        private static Spot SpotOf(FrameworkElement element, FrameworkElement root, IntPtr window)
        {
            if (!element.IsEnabled) return null;
            Rect shown = OnScreen(element);
            for (DependencyObject up = VisualTreeHelper.GetParent(element); up != null; up = VisualTreeHelper.GetParent(up))
                if (up is ScrollViewer view) shown.Intersect(OnScreen(view));
            if (shown.IsEmpty || shown.Width < 1 || shown.Height < 1) return null;
            Rectangle at = Pixels(shown);
            Screen screen = Screen.FromRectangle(at);
            Rectangle seen = Rectangle.Intersect(at, screen.Bounds);
            if (seen.Width * 2 < at.Width || seen.Height * 2 < at.Height) return null;

            double scale = VisualTreeHelper.GetDpi(element).DpiScaleX;
            Rectangle ring = at;
            ring.Inflate((int)(4 * scale), (int)(4 * scale));
            bool menu = root is not Window;
            return new Spot(element.Name, ring, screen, window, scale)
            {
                Menu = menu ? root : null,
                KeepClear = menu ? Rectangle.Union(ring, Pixels(OnScreen(root))) : ring,
                Tall = menu || root.ActualHeight > root.ActualWidth
            };
        }

        private static Rect OnScreen(FrameworkElement e) => new Rect(e.PointToScreen(new Point(0, 0)), e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)));

        private static Rectangle Pixels(Rect r) => Rectangle.FromLTRB((int)Math.Floor(r.Left), (int)Math.Floor(r.Top), (int)Math.Ceiling(r.Right), (int)Math.Ceiling(r.Bottom));
    }

    /// <summary>The dimmed screen with a clear hole and the ring.</summary>
    internal sealed class GuideVeil : FrameworkElement
    {
        private static readonly Brush Dim = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0));   // as the search in the centre dims it
        private Rect? _hole, _ring;

        /// <summary>The rectangles in device pixels, the screen's top-left corner and its scale. No ring: nothing is dimmed.</summary>
        public void Show(Rectangle? hole, Rectangle? ring, System.Drawing.Point origin, double scale)
        {
            Rect? ToDip(Rectangle? r) => r is Rectangle p ? new Rect((p.X - origin.X) / scale, (p.Y - origin.Y) / scale, p.Width / scale, p.Height / scale) : null;
            Rect? newHole = ToDip(hole), newRing = ToDip(ring);
            if (newHole == _hole && newRing == _ring) return;
            (_hole, _ring) = (newHole, newRing);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (_hole is not Rect hole || _ring is not Rect ring) return;
            dc.DrawGeometry(Dim, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(RenderSize)), new RectangleGeometry(hole)));
            dc.DrawRoundedRectangle(null, new Pen((Brush)FindResource("RodaAccent"), 3), ring, 4, 4);
        }
    }

    /// <summary>The card beside the ring: what to do, and Back, Next and Stop.</summary>
    internal sealed class GuideCard : DecoBorder
    {
        private const double WidthDip = 340;
        private const string Icon = "M12 4a8 8 0 1 0 0 16a8 8 0 1 0 0-16z M12 11.5a0.5 0.5 0 1 0 .01 0z";

        private readonly Guide _guide;
        private readonly TextBlock _text = Line(RodaFonts.LargeSize, "RodaBarText"), _inside = Line(RodaFonts.MediumSize, "RodaBarMuted"), _count = Line(RodaFonts.NoteSize, "RodaBarMuted");
        private readonly Button _back, _next;

        public GuideCard(Guide guide, Action<int> go, Action stop)
        {
            _guide = guide;
            _inside.Text = DisplayString.Translate("This is in what the marked button opens. Click that button first.");
            _inside.Margin = new Thickness(0, 8, 0, 0);
            _count.SetResourceReference(TextBlock.FontFamilyProperty, "SmallFontFamily");
            _count.VerticalAlignment = VerticalAlignment.Center;
            _count.Margin = new Thickness(0, 0, 8, 6);

            var frame = new FlyoutFrame { IconData = Icon, Title = guide.Title };
            _back = MakeButton(frame, "Back", () => go(-1));
            _next = MakeButton(frame, "Next", () => go(1));
            Button end = MakeButton(frame, "Stop", stop);
            end.IsCancel = true;   // Esc
            DockPanel.SetDock(_count, Dock.Right);
            frame.Foot = new DockPanel { LastChildFill = false, Children = { _count, _back, _next, end } };
            frame.Body = new StackPanel { Margin = new Thickness(14, 12, 14, 14), Children = { _text, _inside } };

            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(6);
            ClipContent = true;
            RuleEdge = Dock.Top;
            SetResourceReference(BackgroundProperty, "RodaBarPanel");
            SetResourceReference(BorderBrushProperty, "RodaAccent");
            SetResourceReference(RuleProperty, "RodaBarLine");
            Child = frame;
        }

        public void Show(int step, bool missing, bool inside)
        {
            _text.Text = DisplayString.Translate(missing ? _guide.Missing : _guide.Steps[step].Text);
            _inside.Visibility = inside && !missing ? Visibility.Visible : Visibility.Collapsed;
            _count.Text = string.Format(DisplayString.Translate("{0} of {1}"), step + 1, _guide.Steps.Length);
            _back.IsEnabled = step > 0;
            _next.IsEnabled = step < _guide.Steps.Length - 1;
        }

        public Size SizeNow()
        {
            Measure(new Size(WidthDip, double.PositiveInfinity));
            return new Size(WidthDip, DesiredSize.Height);
        }

        private static Button MakeButton(FlyoutFrame frame, string text, Action run)
        {
            var button = new Button { Content = text, Style = (Style)frame.FindResource("FlyoutButton") };
            button.Click += (s, e) => run();
            // an open menu holds the mouse: it takes the press, which closes it, and only the release gets here
            button.PreviewMouseLeftButtonUp += (s, e) => { if (!button.IsMouseCaptured) { e.Handled = true; run(); } };
            return button;
        }

        private static TextBlock Line(double size, string brushKey)
        {
            var line = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap };
            line.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            line.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return line;
        }
    }
}
