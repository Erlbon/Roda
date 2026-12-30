using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.AppBar;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;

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

        /// <summary>A right-click menu of something in the panel is open: an open menu holds the mouse.</summary>
        internal bool MenuOpen => System.Windows.Input.Mouse.Captured is ContextMenu menu && menu.PlacementTarget is UIElement at && GetWindow(at) == this;

        /// <summary>Stepped aside for a full-screen program on its screen.</summary>
        private bool _yielded;

        private readonly DropSlotWindow _dropSlot;

        /// <summary>The time at the screen's top-right corner (2950), above the panel.</summary>
        private readonly CornerClock _corner;

        public PanelWindow(AlertCenter center, IActionCentreOptions options)
        {
#if !RODAPE
            // 1878B (6 Dec 2026): see-through needs a window that can be (RodaSurfaceBack at the theme's step); the PE
            // build stays solid (1890B's rule: WPF draws on the CPU there)
            AllowsTransparency = true;
            SurfaceGlass.Follow(this);
#endif
            InitializeComponent();
            if (OnLeft) MirrorLayout();
            // the window can be narrower than what is in it (PlaceAt): the rail's side stays, the content is cut off
            PanelFrame.Width = PanelWidthDip;
            PanelFrame.HorizontalAlignment = OnLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            Rail.ContextMenuOpening += (s, e) => { if (Rail.ContextMenu != null) PanelColumn.Fit(Rail.ContextMenu, Rail); };
            Rail.FootFrom = RailDrop;   // the drop slot, the bell, You and power are one group against the bottom edge
#if RODAPE
            LightDarkButton.Visibility = Visibility.Collapsed;   // 1887C: Windows PE has no light/dark mode to switch
#endif
            _center = center;
            _options = options;
            _hwnd = Native.MakeNoActivate(this);
            MenuKeyboard.Follow(this, always: true);
            _corner = new CornerClock(this, options);
            Roda.Common.TitleBarPinCover.Mark(_hwnd);   // a window's title-bar pin must not float over the open panel
            PanelColumn.Rail = this;   // what opens from the rail opens beside it
            KeepRailOnTop();
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(() => MoveTo(_target)));   // a screen of another scale: the size again in pixels

            EventHandler onRefresh = (s, e) => Refresh();
            _center.Changed += onRefresh;
            _slideTimer.Tick += SlideTick;

            BuildClockBlock();   // 2546A (9 Dec 2026), PanelWindow.Clock.cs
            BuildTimers();   // 1922A (6 Dec 2026), PanelWindow.Timers.cs
            Refresh();
            UpdatePinLook();
            LoadUser();   // 7 Dec 2026: who is signed in, in the footer (PanelWindow.User.cs)
#if !RODAPE
            FollowGoogleAccount();
#endif

            // Files, text and links go into the drop slot (4257A); it comes first, since AcceptDrops refuses all but bar objects.
            _dropSlot = new DropSlotWindow(new DropSlot(System.IO.Path.Combine(RodaPaths.DataFolder, "drop-slot.dat")), RailDrop);
            _dropSlot.AcceptDrops(this);
            LocationChanged += (s, e) => _dropSlot.PlaceBesideRail();
            IsVisibleChanged += (s, e) => { if (!IsVisible) _dropSlot.Hide(); };   // the rail steps aside for a full-screen program
            // The movable objects (1761): those placed in the panel; a dragged object may be dropped here (1765).
            BarObjectUi.AcceptDrops(this, BarPlace.Panel, RailSpot);
            // 2553A (10 Dec 2026): the three buttons move the same two ways as the icons (right-click, drag). They are
            // made once, so they get their ways to move once; RebuildRail only puts them in or takes them out.
            ActionCentreHost host = ActionCentreHost.Instance;
            foreach (BarObject o in Placements.All.Where(Placements.IsPanelButton))
            {
                Button button = PanelButton(o);
                if (button != null) BarObjectUi.AttachMoving(button, o, () => host.Placements.Get(o), (obj, place) => host.MoveObject(obj, place),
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
                _blockTick.Stop();
                host.PlacementsChanged -= onPlacementsChanged;
                center.Changed -= onCenterChanged;
                _center.Changed -= onRefresh;
                _dropSlot.End();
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
                default: return null;   // Dnd and Presenting are levels of the bell on the rail (16 Dec 2026)
            }
        }

        /// <summary>The window's scale (device pixels per DIP).</summary>
        public double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

        /// <summary>The rail's width in device pixels at the window's scale.</summary>
        private int RailPx => (int)Math.Round(Roda.Common.StatusColumn.RailWidth * DpiScale);

        /// <summary>The panel stands on the left edge (swapped sides): the rail is its right-hand column and the content
        /// opens on its left. Fixed when the window is made; a change of side makes the host build the panel again.</summary>
        private bool OnLeft { get; } = Roda.Common.StatusColumn.OnLeft;

        /// <summary>Rail on the right of the window, content on the left, the lines on the matching edges.</summary>
        private void MirrorLayout()
        {
            PanelFrame.BorderThickness = new Thickness(0, 0, 1, 0);
            PanelFrame.RuleEdge = Dock.Right;
            FrameGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            FrameGrid.ColumnDefinitions[1].Width = new GridLength(59);
            Grid.SetColumn(Rail, 1);
            Grid.SetColumn(ContentFrame, 0);
            ContentFrame.BorderThickness = new Thickness(0, 0, 1, 0);
        }

        /// <summary>The left edge for how far the panel is open: 0 = closed (only the rail on screen), 1 = open.</summary>
        private int XFor(double open)
        {
            double o = Math.Max(0, Math.Min(1, open));
            int hidden = (int)Math.Round((_target.Width - RailPx) * (1 - o));
            return OnLeft ? _target.Left - hidden : _target.Right - RailPx - (int)Math.Round((_target.Width - RailPx) * o);
        }

        /// <summary>The corner clock's anchor: the content column's edge that faces the clock, which sits in the screen's
        /// top corner on the panel's side.</summary>
        private int ContentEdge(double open) => OnLeft ? XFor(open) + _target.Width - RailPx : XFor(open) + RailPx;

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
            UpdatePinLook();
            SetResourceReference(BackgroundProperty, "RodaPanelBack");   // open it lies over the windows (4338A)
            Roda.Common.StatusColumn.Set(true, _options.Pinned);
            TimersShownChanged();   // the live cards tick only while the panel shows
            ClockBlockShownChanged();   // so does the big clock; the month view is read again
            StartSlide(opening: true);
        }

        /// <summary>Moves the panel, open or closed, to its rectangle at once (the screens or the pin changed). It is placed
        /// again where it stands too: the screen beside it may have come or gone.</summary>
        public void MoveTo(System.Drawing.Rectangle target)
        {
            if (_sliding) return;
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
            UpdatePinLook();
            if (_foldChoice.Count > 0) { _foldChoice.Clear(); Refresh(); }
            SetResourceReference(BackgroundProperty, "RodaSurfaceBack");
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
            // 4412A: over the screen's edge, in the same beat as the bars; the clock stands at the top
            if (!yielded) Place();
            bool blurred = TryFindResource("RodaSurfaceBlur") is true;
            Roda.Common.AppBars.Slide(_corner, AppBarEdge.Top, yielded);
            Roda.Common.AppBars.Slide(this, OnLeft ? AppBarEdge.Left : AppBarEdge.Right, yielded, blurred,
                then: () => { if (_yielded) Place(); }, distance: IsShown ? PanelWidthDip : Roda.Common.StatusColumn.RailWidth);
        }

        private void StartSlide(bool opening)
        {
            _slideOpening = opening;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            _slideTimer.Start();
            RailMoved?.Invoke(this, EventArgs.Empty);   // RailBounds is the open or the closed place from now on
        }

        /// <summary>Shows the window where it belongs now (open or closed), or hides it while it has stepped aside.</summary>
        private void Place()
        {
            if (_yielded)
            {
                Hide();
                _corner.Hide();
                return;
            }
            if (!_corner.IsVisible) FitRailClock();
            PlaceAt(XFor(IsShown ? 1 : 0));   // first: the screens may have changed while it was hidden
            if (!IsVisible) Show();
            FollowClock(IsShown ? 1 : 0);
            RailMoved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The time's plate spans the open content column (3120B). On the menu bar's line it spans the whole open
        /// panel (21 Dec 2026), or on a narrow screen only the time (3890C).</summary>
        private void FollowClock(double open)
        {
            int edge = _barLinePx == 0 ? ContentEdge(open)
                : Roda.Common.StatusColumn.ClockSpansPanel ? (OnLeft ? XFor(open) + _target.Width : XFor(open))
                : OnLeft ? int.MinValue : int.MaxValue;
            _corner.FollowPanel(edge);
        }

        /// <summary>The window is as wide as the open panel, so closed, most of it lies past its screen's edge. Where another screen
        /// begins there, the window ends at the edge. Clipping it is not enough: Windows would give the whole window the other
        /// screen's scale, and the blur behind Glass fills it whatever the clip (so the menu bar's line is left out too, 3890C).</summary>
        private void PlaceAt(int x)
        {
            var window = new System.Drawing.Rectangle(x, _target.Top + _barLinePx, _target.Width, _target.Height - _barLinePx);
            if (IsBesideScreen) window.Intersect(_target);
            Native.PlaceTopmost(_hwnd, window.X, window.Y, window.Width, window.Height, show: IsVisible);
        }

        private bool IsBesideScreen => EdgeGeometry.ScreenPastEdge(OnLeft ? PanelSide.Left : PanelSide.Right, _target,
            System.Windows.Forms.Screen.AllScreens.Select(s => s.Bounds));

        /// <summary>The screens are changing, and the panel follows when they are done: until then nothing past its old edge shows.</summary>
        public void CutAtEdge()
        {
            if (!_yielded && !_sliding && IsBesideScreen) PlaceAt(XFor(IsShown ? 1 : 0));
        }

        private void SlideTick(object sender, EventArgs e)
        {
            // beside another screen it opens at once: a window that grows with every step shows gaps until it is drawn again
            double t = IsBesideScreen ? 1 : Math.Min(1, (DateTime.UtcNow - _slideStart).TotalMilliseconds / SlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            double open = _slideOpening ? eased : 1 - eased;
            if (!_yielded)
            {
                PlaceAt(XFor(open));
                FollowClock(open);
            }
            if (t >= 1)
            {
                _slideTimer.Stop();
                _sliding = false;
                if (_slideOpening) Roda.Common.StatusColumn.SetStandsOpen();
                ShowBigClock();   // closed: the face stops gliding once it has slid off the screen
            }
        }

        private void Refresh()
        {
            // a text set again is not seen by AutoTranslate while its block keeps its size, so these are put in the chosen language here
            DateTime now = DateTime.Now;
            RefreshWaiting(now);
            if (_showHistory)
            {
                var items = _center.History.OrderByDescending(h => h.Alert.Created).Select(h => AlertItem.FromHistory(h, now)).ToList();
                AlertList.ItemsSource = ByDay(items);
                ListTitle.Text = AutoTranslate.Text("History");
                ClearButton.Content = AutoTranslate.Text(items.Count > 0 ? "Clear history" : null);
                EmptyText.Text = AutoTranslate.Text("Nothing in the history yet.");
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                HistoryLink.Content = AutoTranslate.Text("< Back to alerts");
            }
            else
            {
                var items = _center.Active.Where(a => a.WaitingSince == null)
                    .GroupBy(a => (a.Stack, a.Held, a.Created.Date))
                    .Select(g => AlertItem.FromActive(g.First(), now, _foldChoice.TryGetValue(g.First().Id, out bool open) ? open : (bool?)null, g.Count()))
                    .ToList();
                AlertList.ItemsSource = ByDay(items);
                ListTitle.Text = AutoTranslate.Text(items.Count == 0 ? "Alerts" : $"Alerts ({items.Count})");
                ClearButton.Content = AutoTranslate.Text(ShownAlerts > 0 ? "Dismiss all" : null);
                EmptyText.Text = AutoTranslate.Text("No alerts.");
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                HistoryLink.Content = AutoTranslate.Text("History");
            }

            ShowAlertCount();
        }

        /// <summary>The cards under a date line each; they come newest first.</summary>
        private static ListCollectionView ByDay(System.Collections.Generic.List<AlertItem> items)
        {
            var view = new ListCollectionView(items);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AlertItem.Day)));
            return view;
        }

        /// <summary>The slow pulse of a mark that says something is on: Presentation Mode's dot, the network icon's lights.</summary>
        public static readonly System.Windows.Media.Animation.DoubleAnimation SlowBlink = MakeSlowBlink(0.15);

        /// <summary>The same for the developer channel's icon, which must be in sight all the time (the owner, 26 Dec 2026).</summary>
        public static readonly System.Windows.Media.Animation.DoubleAnimation ChannelBlink = MakeSlowBlink(0.4);

        private static System.Windows.Media.Animation.DoubleAnimation MakeSlowBlink(double faintest)
        {
            var blink = new System.Windows.Media.Animation.DoubleAnimation(1, faintest, new Duration(TimeSpan.FromSeconds(1.2)))
                { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(blink, 10);   // it can run all day, and the panel is a layered window
            return blink;
        }

        /// <summary>The pushpin (17 Dec 2026): stuck in with its shadow while pinned, the whole needle while not.</summary>
        internal static void SetPinLook(ContentControl icon, bool pinned)
        {
            icon.SetResourceReference(ContentControl.ContentTemplateProperty, Roda.Common.IconSets.Key(pinned ? Roda.Common.IconSets.PinIn : Roda.Common.IconSets.PinOut));
            icon.SetResourceReference(Control.ForegroundProperty, "RodaIconInk");
        }

        /// <summary>7 Dec 2026: the panel's buttons are flat; one that is switched on (the pin, do not disturb, the open
        /// timers block) looks pushed. The owner: "keep all flat default, and then show as pushed when they are selected".</summary>
        private static void SetSelected(Button button, bool on) => Roda.Common.IconFrame.SetSelected(button, on);

        private void RailPin_Click(object sender, RoutedEventArgs e) => ActionCentreHost.Instance?.TogglePin();

        private void RailDrop_Click(object sender, RoutedEventArgs e) => _dropSlot.Toggle();

        private void UpdatePinLook()
        {
            bool on = Roda.Common.StatusColumn.PinIsIn(IsShown, _options.Pinned, _options.PinnedClosed);
            RailPin.ToolTip = AutoTranslate.Text(_options.Pinned ? "Unpin: give the room back to the windows"
                : on ? "Unpin: the screen's edge opens the panel again"
                : IsShown ? "Keep the panel open" : "Keep the panel closed");
            SetSelected(RailPin, on);
            SetPinLook(RailPinIcon, on);
        }

        /// <summary>The rail's pin, the control channel (1804A), or closing a pinned panel.</summary>
        public void SetPinned(bool pinned)
        {
            if (_options.Pinned == pinned) return;
            _options.Pinned = pinned;
            if (pinned) _options.PinnedClosed = false;
            UpdatePinLook();
            Roda.Common.StatusColumn.Set(IsShown, pinned);
            PinChanged?.Invoke();
        }

        /// <summary>The rail's pin on a closed panel. The windows keep their room, so no strip changes.</summary>
        public void SetPinnedClosed(bool pinnedClosed)
        {
            _options.PinnedClosed = pinnedClosed;
            UpdatePinLook();
        }

        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            string uri = (string)((FrameworkElement)sender).Tag;
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
            catch (Exception ex) { ShellLogger.Warning("Action centre: could not open " + uri + ": " + ex.Message); }
        }

        /// <summary>Raised with a Roda command identifier: "Sleep", "LogOff", "Restart" or "ShutDown" (1780).</summary>
        public event Action<string> CommandRequested;

        private void Power_Click(object sender, RoutedEventArgs e)
        {
            CommandRequested?.Invoke((string)((FrameworkElement)sender).Tag);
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
            _center.DismissBundle((Guid)((FrameworkElement)sender).Tag);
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
