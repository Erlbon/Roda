using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    public partial class PanelWindow : Window
    {
        public const double PanelWidthDip = 380;

        private readonly AlertCenter _center;
        private readonly IActionCentreOptions _options;
        private IntPtr _hwnd;
        private bool _showHistory;
        private readonly DispatcherTimer _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private DateTime _slideStart;
        private bool _sliding;
        private bool _slideOpening;
        private System.Drawing.Rectangle _target;
        private const int SlideMs = 170;

        /// <summary>The panel's rectangle in device pixels while it is open (or sliding open).</summary>
        public System.Drawing.Rectangle OpenBounds => _target;

        public bool IsShown { get; private set; }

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
            Native.CoverTitleBarPins(_hwnd);   // a window's title-bar pin must not float over the open panel

            _center.Changed += (s, e) => Refresh();
            _slideTimer.Tick += SlideTick;

            BuildClockBlock();   // 2546A (9 Dec 2026), PanelWindow.Clock.cs
            BuildTimers();   // 1922A (6 Dec 2026), PanelWindow.Timers.cs
            Refresh();
            UpdatePinLook();
            LoadUser();   // 7 Dec 2026: who is signed in, in the footer (PanelWindow.User.cs)

            // The movable objects (1761): those placed in the panel; a dragged object may be dropped here (1765).
            BarObjectUi.AcceptDrops(this, BarPlace.Panel);
            // 2553A (10 Dec 2026): the three buttons move the same two ways as the icons (right-click, drag). They are
            // made once, so they get their ways to move once; RebuildStrip only puts them in or takes them out.
            ActionCentreHost host = ActionCentreHost.Instance;
            foreach (BarObject o in Placements.All.Where(Placements.IsPanelButton))
            {
                Button button = PanelButton(o);
                if (button != null) BarObjectUi.AttachMoving(button, o, () => BarPlace.Panel, (obj, place) => host.MoveObject(obj, place));
            }
            RebuildStrip();
            host.PlacementsChanged += (s, e) => RebuildStrip();
        }

        /// <summary>The gap around each item of the top group, so its two lines do not touch (2553A).</summary>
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
                case BarObject.Dnd: return DndButton;
                default: return null;
            }
        }

        /// <summary>
        /// Puts the top group together (2553A): the pin first, then every object placed in the panel, in
        /// <see cref="Placements.All"/>'s order. The WrapPanel takes it to a second line when it is full.
        /// </summary>
        private void RebuildStrip()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            TopGroup.Children.Clear();
            PinButton.Margin = SlotMargin;
            TopGroup.Children.Add(PinButton);   // the pin stays in the panel and does not move
            foreach (BarObject o in host.Placements.In(BarPlace.Panel))
            {
                if (Placements.IsPanelButton(o))
                {
                    Button button = PanelButton(o);
                    if (button == null) continue;
                    button.Margin = SlotMargin;
                    TopGroup.Children.Add(button);
                    continue;
                }

                UIElement live = null;
                try { live = host.CreateObject(o); }
                catch (Exception ex) { Debug.WriteLine("Action centre: could not make the " + o + " item: " + ex.Message); }

                // Roda change (7 Dec 2026): an object with nothing behind it (Bluetooth and brightness until they are
                // built, the battery on a PC without one) is not shown; Erlend: "Why are we showing icons with functions
                // we don't have?"
                if (!(live is FrameworkElement content)) continue;
                var slot = new Border
                {
                    MinWidth = 44, Height = 40, Margin = SlotMargin,
                    Background = Brushes.Transparent,
                    Child = content
                };
                // an item that hides itself (the mouse and keyboard item while no device answers, 2881) takes its slot along
                slot.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = content });
                BarObject captured = o;
                BarObjectUi.AttachMoving(slot, captured, () => BarPlace.Panel, (obj, place) => host.MoveObject(obj, place));
                TopGroup.Children.Add(slot);
            }
        }

        /// <summary>Slides the panel in at the right edge of the primary screen's work area (no reserved strip).</summary>
        public void SlideIn()
        {
            System.Drawing.Rectangle wa = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Round(PanelWidthDip * scale);
            SlideIn(new System.Drawing.Rectangle(wa.Right - w, wa.Top, w, wa.Height));
        }

        /// <summary>Slides the panel in to the given rectangle (device pixels), from beyond its right side.</summary>
        public void SlideIn(System.Drawing.Rectangle target)
        {
            if (IsShown) return;
            _target = target;

            Refresh();
            IsShown = true;
            Roda.Common.StatusColumn.Set(true, _options.Pinned);   // 2614B: the window bar's foot widens to the panel's width
            TimersShownChanged();   // the live cards tick only while the panel shows
            ClockBlockShownChanged();   // so does the big clock; the month view is read again
            if (!IsVisible) Show();
            _slideOpening = true;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            Native.PlaceTopmost(_hwnd, _target.Right, _target.Top, _target.Width, _target.Height);
            _slideTimer.Start();
        }

        /// <summary>Moves an open panel to a new rectangle at once (the work area changed while it was pinned).</summary>
        public void MoveTo(System.Drawing.Rectangle target)
        {
            if (!IsShown || _sliding || target == _target) return;
            _target = target;
            Native.PlaceTopmost(_hwnd, _target.Left, _target.Top, _target.Width, _target.Height);
        }

        /// <summary>Raised when the pin is switched on or off (the host widens or narrows the reserved strip, 1796A).</summary>
        public event Action PinChanged;

        public void SlideOut()
        {
            if (!IsShown) return;
            IsShown = false;
            Roda.Common.StatusColumn.Set(false, _options.Pinned);   // 2614B: the foot narrows again (pinned, it stays wide)
            TimersShownChanged();   // stops the tick and folds the timers block (2172A)
            ClockBlockShownChanged();
            _slideOpening = false;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            _slideTimer.Start();
        }

        private void SlideTick(object sender, EventArgs e)
        {
            double t = Math.Min(1, (DateTime.UtcNow - _slideStart).TotalMilliseconds / SlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            double shown = _slideOpening ? eased : 1 - eased;      // 0 = off screen, 1 = fully in
            int x = EdgeGeometry.SlideX(PanelSide.Right, _target, shown);
            Native.PlaceTopmost(_hwnd, x, _target.Top, _target.Width, _target.Height);
            if (t >= 1)
            {
                _slideTimer.Stop();
                _sliding = false;
                if (!_slideOpening) Hide();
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
                var items = _center.Active.Select(a => AlertItem.FromActive(a, now)).ToList();
                AlertList.ItemsSource = items;
                int held = _center.HeldCount;
                ListTitle.Text = items.Count == 0 ? "Alerts" : $"Alerts ({items.Count})";
                ClearButton.Content = _center.Visible.Count > 0 ? "Dismiss all" : null;
                EmptyText.Text = "No alerts.";
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                HistoryLink.Content = "History";
            }

            DndState s = _center.Dnd;
            DndStatus.Text = BarButtonItem.DndStatusText(_center);   // shared with the menu bar's button (2553A)
            // 7 Dec 2026: the small button (was a card with a switch): amber while on, by hand or automatically
            bool dndOn = BarButtonItem.DndOn(s);
            Brush amber = (Brush)TryFindResource("RodaBarAmber") ?? Brushes.Orange;
            DndIcon.Stroke = dndOn ? amber : (Brush)TryFindResource("RodaBarText");
            SetSelected(DndButton, s.Manual);
        }

        private void UpdatePinLook()
        {
            Brush on = (Brush)TryFindResource("RodaBarAmber") ?? Brushes.Orange;
            PinButton.ToolTip = _options.Pinned ? "Unpin: close when the pointer leaves" : "Keep the panel open";
            SetSelected(PinButton, _options.Pinned);
            // 10 Dec 2026: pinned, the pushpin is filled amber and its part lines (head, waist, collar) are drawn in the
            // colour behind it, so they stay visible (approved with PIN-CANDIDATE-9AD8C562)
            // pinned: the pin pushed in (IconPin); unpinned: the pin out of the cork (IconPinOff)
            PinIcon.Data = (Geometry)TryFindResource(_options.Pinned ? "IconPin" : "IconPinOff");
            PinIcon.Stroke = _options.Pinned ? PinCutBrush(PinButton) : (Brush)TryFindResource("RodaBarText");
            PinIcon.Fill = _options.Pinned ? on : Brushes.Transparent;
        }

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

        private void Pin_Click(object sender, RoutedEventArgs e) => SetPinned(!_options.Pinned);

        /// <summary>The pin button, or the control channel (1804A).</summary>
        public void SetPinned(bool pinned)
        {
            if (_options.Pinned == pinned) return;
            _options.Pinned = pinned;
            UpdatePinLook();
            Roda.Common.StatusColumn.Set(IsShown, pinned);   // 2614B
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
            // 7 Dec 2026: a button now, so each click switches it. 2553A: the same way as the menu bar's button
            ActionCentreHost.Instance?.SetDoNotDisturb(!_center.Dnd.Manual);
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
