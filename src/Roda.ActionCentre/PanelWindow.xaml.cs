using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;

namespace Roda.ActionCentre
{
    public partial class PanelWindow : Window
    {
        public const double PanelWidthDip = Roda.Common.StatusColumn.PanelWidth;

        private readonly AlertCenter _center;
        private readonly IActionCentreOptions _options;
        private IntPtr _hwnd;
        private bool _showHistory;

        /// <summary>3141A: what the reader opened or folded by hand while the panel has been open; forgotten when it closes.</summary>
        private readonly System.Collections.Generic.Dictionary<Guid, bool> _foldChoice = new System.Collections.Generic.Dictionary<Guid, bool>();
        private readonly DispatcherTimer _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private DateTime _slideStart;
        private bool _sliding;
        private bool _slideOpening;
        private System.Drawing.Rectangle _target;
        private const int SlideMs = 170;

        /// <summary>The panel's rectangle in device pixels while it is open (or sliding open).</summary>
        public System.Drawing.Rectangle OpenBounds => _target;

        /// <summary>Open: the whole panel is on screen. Closed, only the rail shows (2788B).</summary>
        public bool IsShown { get; private set; }

        /// <summary>Stepped aside for a full-screen program on its screen.</summary>
        private bool _yielded;

        /// <summary>The time at the screen's top-right corner (2950), above the panel.</summary>
        private readonly CornerClock _corner;

        /// <summary>Power at the screen's lower-right corner (3123B), above the panel.</summary>
        private readonly CornerPower _power;

        public PanelWindow(AlertCenter center, IActionCentreOptions options)
        {
#if !RODAPE
            // 1878B (6 Dec 2026): see-through needs a window that can be (RodaSurfaceBack at the theme's step); the PE
            // build stays solid (1890B's rule: WPF draws on the CPU there)
            AllowsTransparency = true;
            SurfaceGlass.Follow(this);
#endif
            InitializeComponent();
#if RODAPE
            LightDarkButton.Visibility = Visibility.Collapsed;   // 1887C: Windows PE has no light/dark mode to switch
#endif
            _center = center;
            _options = options;
            _hwnd = Native.MakeNoActivate(this);
            _corner = new CornerClock(this, options);
            _power = new CornerPower(this, id => CommandRequested?.Invoke(id));
            Native.CoverTitleBarPins(_hwnd);   // a window's title-bar pin must not float over the open panel
            PanelColumn.Rail = this;   // what opens from the rail opens beside it
            KeepRailOnTop();

            _center.Changed += (s, e) => Refresh();
            _slideTimer.Tick += SlideTick;

            BuildClockBlock();   // 2546A (9 Dec 2026), PanelWindow.Clock.cs
            BuildTimers();   // 1922A (6 Dec 2026), PanelWindow.Timers.cs
            Refresh();
            UpdatePinLook();
            LoadUser();   // 7 Dec 2026: who is signed in, in the footer (PanelWindow.User.cs)

            // The movable objects (1761): those placed in the panel; a dragged object may be dropped here (1765).
            BarObjectUi.AcceptDrops(this, BarPlace.Panel, RailSpot);
            // 2553A (10 Dec 2026): the three buttons move the same two ways as the icons (right-click, drag). They are
            // made once, so they get their ways to move once; RebuildRail only puts them in or takes them out.
            ActionCentreHost host = ActionCentreHost.Instance;
            foreach (BarObject o in Placements.All.Where(Placements.IsPanelButton))
            {
                Button button = PanelButton(o);
                if (button != null) BarObjectUi.AttachMoving(button, o, () => BarPlace.Panel, (obj, place) => host.MoveObject(obj, place),
                                                              ownMenu: o == BarObject.LightDark ? ThemeChoiceMenu.Build : (Func<ContextMenu>)null);
            }
            RebuildRail();
            EventHandler onPlacementsChanged = (s, e) => RebuildRail();
            EventHandler onCenterChanged = (s, e) => ShowAlertCount();
            host.PlacementsChanged += onPlacementsChanged;
            center.Changed += onCenterChanged;
            Closed += (s, e) =>
            {
                _slideTimer.Stop();
                host.PlacementsChanged -= onPlacementsChanged;
                center.Changed -= onCenterChanged;
            };
            ShowAlertCount();
            TickRailClock();
        }

        /// <summary>The gap around each item of the rail, so they do not touch (2553A).</summary>
        private static readonly Thickness SlotMargin = new Thickness(2);

        /// <summary>The panel's own button for one of the three (2553A). Null for light/dark in RodaPE, which has no light/dark mode.</summary>
        private Button PanelButton(BarObject o)
        {
            switch (o)
            {
#if RODAPE
                case BarObject.LightDark: return null;
#else
                case BarObject.LightDark: return LightDarkButton;
#endif
                case BarObject.Timers: return TimersButton;
                case BarObject.Dnd: return DndButton;   // 3124C: Presenting is a level of this button on the rail
                default: return null;
            }
        }

        /// <summary>The window's scale (device pixels per DIP).</summary>
        public double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

        /// <summary>The rail's width in device pixels at the window's scale.</summary>
        private int RailPx => (int)Math.Round(Roda.Common.StatusColumn.RailWidth * DpiScale);

        /// <summary>The left edge for how far the panel is open: 0 = closed (only the rail on screen), 1 = open.</summary>
        private int XFor(double open) => _target.Right - RailPx - (int)Math.Round((_target.Width - RailPx) * Math.Max(0, Math.Min(1, open)));

        /// <summary>Puts the closed panel, the rail, at the right edge of <paramref name="target"/>'s screen (device pixels:
        /// the open panel's rectangle). Called once when the status panel starts.</summary>
        public void Rest(System.Drawing.Rectangle target)
        {
            _target = target;
            FitRailClock();
            Place();
        }

        /// <summary>Slides the panel open to the given rectangle (device pixels): the rail moves left with it, and the
        /// content opens on its right against the screen edge (2788B).</summary>
        public void SlideIn(System.Drawing.Rectangle target)
        {
            if (IsShown) return;
            _target = target;
            FitRailClock();

            Refresh();
            IsShown = true;
            RailPin.Visibility = Visibility.Visible;   // 2951: closed, the time covers the pin's cell
            Roda.Common.StatusColumn.Set(true, _options.Pinned);   // the menu bar's arrow turns (2795B)
            TimersShownChanged();   // the live cards tick only while the panel shows
            ClockBlockShownChanged();   // so does the big clock; the month view is read again
            StartSlide(opening: true);
        }

        /// <summary>Moves the panel, open or closed, to a new rectangle at once (the screens or the pin changed).</summary>
        public void MoveTo(System.Drawing.Rectangle target)
        {
            if (_sliding || target == _target) return;
            _target = target;
            FitRailClock();
            Place();
        }

        /// <summary>Raised when the pin is switched on or off (the host widens or narrows the reserved strip, 1796A).</summary>
        public event Action PinChanged;

        public void SlideOut()
        {
            if (!IsShown) return;
            IsShown = false;
            if (_foldChoice.Count > 0) { _foldChoice.Clear(); Refresh(); }
            RailPin.Visibility = Visibility.Hidden;
            Roda.Common.StatusColumn.Set(false, _options.Pinned);
            TimersShownChanged();   // stops the tick and folds the timers block (2172A)
            ClockBlockShownChanged();
            StartSlide(opening: false);
        }

        /// <summary>A full-screen program on the rail's screen: the rail steps aside, and comes back when it leaves.</summary>
        public void SetYielded(bool yielded)
        {
            if (_yielded == yielded) return;
            _yielded = yielded;
            Place();
        }

        private void StartSlide(bool opening)
        {
            _slideOpening = opening;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            _slideTimer.Start();
        }

        /// <summary>Shows the window where it belongs now (open or closed), or hides it while it has stepped aside.</summary>
        private void Place()
        {
            if (_yielded)
            {
                Hide();
                _corner.Hide();
                _power.Hide();
                return;
            }
            if (!_corner.IsVisible) FitRailClock();
            if (!IsVisible) Show();
            Native.PlaceTopmost(_hwnd, XFor(IsShown ? 1 : 0), _target.Top, _target.Width, _target.Height);
            _corner.FollowPanel(XFor(IsShown ? 1 : 0) + RailPx);
        }

        private void SlideTick(object sender, EventArgs e)
        {
            double t = Math.Min(1, (DateTime.UtcNow - _slideStart).TotalMilliseconds / SlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            double open = _slideOpening ? eased : 1 - eased;
            if (!_yielded)
            {
                Native.PlaceTopmost(_hwnd, XFor(open), _target.Top, _target.Width, _target.Height);
                _corner.FollowPanel(XFor(open) + RailPx);
            }
            if (t >= 1)
            {
                _slideTimer.Stop();
                _sliding = false;
                ShowBigClock();   // closed: the face stops gliding once it has slid off the screen
            }
        }

        private void Refresh()
        {
            DateTime now = DateTime.Now;
            if (_showHistory)
            {
                var items = _center.History.Select(h => AlertItem.FromHistory(h, now)).ToList();
                AlertList.ItemsSource = items;
                ListTitle.Text = "History";
                ClearButton.Content = items.Count > 0 ? "Clear history" : null;
                EmptyText.Text = "Nothing in the history yet.";
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                HistoryLink.Content = "< Back to alerts";
            }
            else
            {
                var items = _center.Active.Select(a => AlertItem.FromActive(a, now, _foldChoice.TryGetValue(a.Id, out bool open) ? open : (bool?)null)).ToList();
                AlertList.ItemsSource = items;
                int held = _center.HeldCount;
                ListTitle.Text = items.Count == 0 ? "Alerts" : $"Alerts ({items.Count})";
                ClearButton.Content = _center.Visible.Count > 0 ? "Dismiss all" : null;
                EmptyText.Text = "No alerts.";
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                HistoryLink.Content = "History";
            }

            DndState s = _center.Dnd;
            StateLevel level = StateButton.LevelOf(s);
            DndTitle.Text = level == StateLevel.Presenting ? "Presenting" : "Do not disturb";
            DndStatus.Text = level == StateLevel.Presenting ? BarButtonItem.PresentingStatusText() : BarButtonItem.DndStatusText(_center);
            Brush amber = (Brush)TryFindResource("RodaBarAmber") ?? Brushes.Orange;
            DndIcon.Stroke = level == StateLevel.DoNotDisturb ? amber : (Brush)TryFindResource("RodaBarText");
            SetSelected(DndButton, s.Manual && level == StateLevel.DoNotDisturb);
            PresentingDot.Fill = AlertItem.Red;
            PresentingDot.Visibility = level == StateLevel.Presenting ? Visibility.Visible : Visibility.Collapsed;
            if (level == StateLevel.Presenting) PresentingDot.BeginAnimation(OpacityProperty, SlowBlink);
            else PresentingDot.BeginAnimation(OpacityProperty, null);
        }

        private static readonly System.Windows.Media.Animation.DoubleAnimation SlowBlink = new System.Windows.Media.Animation.DoubleAnimation(1, 0.15,
            new Duration(TimeSpan.FromSeconds(1.2))) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };

        /// <summary>The colour of the pinned pushpin's part lines: what is behind the pin, so the lines read as cut into
        /// the amber. The button's own background when it has one (a switched-on button), otherwise the panel's.</summary>
        internal static Brush PinCutBrush(Button button)
        {
            if (button.Background is SolidColorBrush own && own.Color.A > 0) return own;
            return (Brush)button.TryFindResource("RodaSurfaceBack") ?? Brushes.Black;
        }

        /// <summary>7 Dec 2026: the panel's buttons are flat; one that is switched on (the pin, do not disturb, the open
        /// timers block) looks pushed. Erlend: "keep all flat default, and then show as pushed when they are selected".</summary>
        private void SetSelected(Button button, bool on)
        {
            if (on)
            {
                button.SetResourceReference(Control.BackgroundProperty, "RodaBarActive");
                button.SetResourceReference(Control.BorderBrushProperty, "RodaBarLine");
            }
            else
            {
                button.Background = Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;
            }
        }

        /// <summary>The rail's pin (13 Dec 2026): pinning opens the panel and keeps its room on the screen; unpinning gives
        /// the room back to the windows and leaves the panel open until it is closed.</summary>
        private void RailPin_Click(object sender, RoutedEventArgs e) => ActionCentreHost.Instance?.SetPinned(!_options.Pinned);

        /// <summary>Pinned, the pushpin is in the cork, filled amber, its part lines cut in the pushed button's colour
        /// (PIN-CANDIDATE-9AD8C562); unpinned, it is out of the cork.</summary>
        private void UpdatePinLook()
        {
            bool on = _options.Pinned;
            RailPin.ToolTip = on ? "Unpin: give the room back to the windows" : "Keep the panel open";
            SetSelected(RailPin, on);
            RailPinIcon.Data = (Geometry)TryFindResource(on ? "IconPin" : "IconPinOff");
            RailPinIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, on ? "RodaBarActive" : "RodaBarText");
            if (on) RailPinIcon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaBarAmber");
            else RailPinIcon.Fill = Brushes.Transparent;
        }

        /// <summary>The rail's pin, the control channel (1804A), or closing a pinned panel.</summary>
        public void SetPinned(bool pinned)
        {
            if (_options.Pinned == pinned) return;
            _options.Pinned = pinned;
            UpdatePinLook();
            Roda.Common.StatusColumn.Set(IsShown, pinned);
            PinChanged?.Invoke();
        }

        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            string uri = (string)((FrameworkElement)sender).Tag;
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
            catch (Exception ex) { Debug.WriteLine("Action centre: could not open " + uri + ": " + ex.Message); }
        }

        /// <summary>Raised with a Roda command identifier: "Sleep", "LogOff", "Restart" or "ShutDown" (1780).</summary>
        public event Action<string> CommandRequested;

        private void Power_Click(object sender, RoutedEventArgs e)
        {
            CommandRequested?.Invoke((string)((FrameworkElement)sender).Tag);
        }

        private void Dnd_Click(object sender, RoutedEventArgs e)
        {
            ActionCentreHost.Instance?.StepState();   // 3124C: off, Do not disturb, Presenting
            Refresh();
        }

        /// <summary>3140B: the card's top line folds the card to that line, or opens it. History entries are not folded.</summary>
        private void Fold_Click(object sender, RoutedEventArgs e)
        {
            if (_showHistory) return;
            var id = (Guid)((FrameworkElement)sender).Tag;
            bool wasOpen = ((FrameworkElement)sender).DataContext is AlertItem item && item.IsOpen;
            _foldChoice[id] = !wasOpen;
            Refresh();
        }

        private void Dismiss_Click(object sender, RoutedEventArgs e)
        {
            _center.Dismiss((Guid)((FrameworkElement)sender).Tag);
        }

        // 1877B (6 Dec 2026): the alert's own button ("Restart Roda")
        private void AlertAction_Click(object sender, RoutedEventArgs e)
        {
            _center.RunAction((Guid)((FrameworkElement)sender).Tag);
        }

        // 2744A (11 Dec 2026): the alert's second button ("Not now")
        private void AlertSecond_Click(object sender, RoutedEventArgs e)
        {
            _center.RunSecond((Guid)((FrameworkElement)sender).Tag);
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            if (_showHistory) _center.ClearHistory();
            else _center.DismissAllVisible();
        }

        private void History_Click(object sender, RoutedEventArgs e)
        {
            _showHistory = !_showHistory;
            Refresh();
        }
    }
}
