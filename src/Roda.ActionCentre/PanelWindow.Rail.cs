// Roda addition (12 Dec 2026, 2788B, 2789C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The rail: the status panel's left 60 DIP, always on screen from the top edge to the bottom edge (2788B). Icons
    /// only, stacked (2789C): the clock on the menu bar's line, the objects placed in the panel, the alerts; at the foot
    /// You, and power in the lower-right corner (the window list and Show desktop left the rail, 16 Dec 2026).
    /// </summary>
    public partial class PanelWindow
    {
        /// <summary>The rail's rectangle on screen (device pixels), open or closed; and its window. The program icons in
        /// the rail tell Windows where they are with it.</summary>
        public System.Drawing.Rectangle RailBounds => new System.Drawing.Rectangle(
            OnLeft ? XFor(IsShown ? 1 : 0) + _target.Width - RailPx : XFor(IsShown ? 1 : 0), _target.Top, RailPx, _target.Height);

        public IntPtr RailHandle => _hwnd;

        /// <summary>Raised when the rail has been placed, moved, opened or closed, so <see cref="RailBounds"/> may differ.</summary>
        public static event EventHandler RailMoved;

        /// <summary>The bars are always-on-top windows too, and they come in front of the rail's ends when they take the
        /// focus or open a popup of their own (the window list lifts its bar with it). Each bar says when its place in
        /// the stacking order changed, and the rail goes back on top.</summary>
        private void KeepRailOnTop()
        {
            StatusColumn.BarRestacked += RaiseRailSoon;
            Closed += (s, e) => StatusColumn.BarRestacked -= RaiseRailSoon;
            void onBarsAside(string device, bool aside) => Dispatcher.BeginInvoke(new Action(TickRailClock));
            ScreenRoles.BarsAside += onBarsAside;
            Closed += (s, e) => ScreenRoles.BarsAside -= onBarsAside;
        }

        /// <summary>Once a second (the host's slow timer): a bar that came in front without saying so (seen at start-up in
        /// the Roda-Test VM) is behind the rail again within a second. Nothing moves when the rail is on top already.</summary>
        internal void KeepRailOnTopTick()
        {
            if (IsVisible) Native.RaiseAbove(_hwnd, StatusColumn.Bars);
        }

        /// <summary>After what is going on now (a popup being placed, a window being activated) has finished.</summary>
        private void RaiseRailSoon() => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Native.RaiseAbove(_hwnd, StatusColumn.Bars); }),
            System.Windows.Threading.DispatcherPriority.Background);

        /// <summary>Where the rail's middle starts: the item after the pin.</summary>
        private int MiddleStart => Rail.Children.IndexOf(RailPin) + 1;

        /// <summary>Puts the rail's middle together, between the pin and the drop slot: every object placed in the panel, in
        /// <see cref="Placements.All"/>'s order, one under the other; the program icons take what height is left (3060).</summary>
        private void RebuildRail()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            int start = MiddleStart;
            while (!ReferenceEquals(Rail.Children[start], RailDrop)) Rail.Children.RemoveAt(start);
            Rail.Space = null;
            Rail.ContextMenu = null;
            _railObjects.Clear();
            _railItems.Clear();
            int at = start;
            string lastGroup = null;
            void Add(UIElement item, BarObject o)
            {
                string group = host.Placements.Group(o);
                if (lastGroup != null && lastGroup != group) Rail.Children.Insert(at++, GroupLine());   // 3127A
                lastGroup = group;
                Rail.Children.Insert(at++, item);
                _railObjects.Add(o);
                _railItems.Add(item);
            }
            foreach (BarObject o in host.Placements.OnRail(host.NoRoomOnBar))
            {
                if (Placements.IsPanelButton(o))
                {
                    Button button = PanelButton(o);
                    if (button == null) continue;
                    button.Margin = SlotMargin;
                    Add(button, o);
                    continue;
                }

                UIElement live = null;
                try { live = host.CreateObject(o); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Error($"Action centre: could not make the {o} item on the rail: {ex}"); }

                // Roda change (7 Dec 2026): an object with nothing behind it (the battery on a PC without one) is not
                // shown; the owner: "Why are we showing icons with functions we don't have?"
                if (!(live is FrameworkElement content)) continue;
                // the program icons are a column of their own, as tall as there are icons; the rest fit one slot
                var slot = o == BarObject.Tray
                    ? new Border { Width = 56, Margin = SlotMargin, Background = Brushes.Transparent, Child = content }
                    : new Border
                    {
                        Width = SlotSize.Width, Height = SlotSize.Height, Margin = SlotMargin,
                        Background = Brushes.Transparent,
                        Child = new Viewbox { Child = content, StretchDirection = StretchDirection.DownOnly }
                    };
                if (o != BarObject.Tray) FitIconOnLoad(content);
                // the menu bar's objects take the rail's text colour, as the panel's own buttons do
                content.SetResourceReference(Control.ForegroundProperty, "RodaIconInk");
                // an item that hides itself (the mouse and keyboard item while no device answers, 2891) takes its slot along
                slot.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = content });
                // the saved place: one that is only here for lack of room is offered "Move to the status panel"
                BarObjectUi.AttachMoving(slot, o, () => host.Placements.Get(o), (obj, place) => host.MoveObject(obj, place),
                                         innerFirst: o == BarObject.Tray);
                slot.ContextMenuOpening += RailMenuOpening;
                Add(slot, o);
                if (o == BarObject.Tray) { Rail.Space = slot; Rail.ContextMenu = content.ContextMenu; }
            }
        }

        /// <summary>The menu bar's objects are drawn on grids of 16 and 24 with room round them; on the rail each icon's
        /// drawing is as large as the panel's own (21 DIP inside their 22), so the rail reads as one set (13 Dec 2026).</summary>
        private void FitIconOnLoad(FrameworkElement content)
        {
            RoutedEventHandler loaded = null;
            loaded = (s, e) =>
            {
                content.Loaded -= loaded;
                // after the icons' own Loaded, which set them on pixels first
                Dispatcher.BeginInvoke(new Action(() => FitIcon(content)), System.Windows.Threading.DispatcherPriority.Loaded);
            };
            content.Loaded += loaded;
        }

        /// <summary>The icon drawn 21 DIP across and centred in a frame of the slot's size (44 by 40), so nothing shrinks it
        /// to fit; the frame is the menu item's (its hover box) or the one round the sound icon.</summary>
        private static void FitIcon(FrameworkElement content)
        {
            Control frame;
            FrameworkElement icon;
            if (First<MenuItem>(content) is MenuItem item && item.Header is FrameworkElement header)
            {
                frame = item; icon = header;
                if (header is Shape drawing) drawing.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
            }
            else if (First<Path>(content) is Path path && path.Parent is Border border && border.TemplatedParent == null)
            {
                IconLine.FitTo(path, 21);
                path.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");   // drawn in the menu's text colour
                border.Padding = new Thickness(0);
                border.Width = SlotSize.Width;
                border.Height = SlotSize.Height;
                path.HorizontalAlignment = HorizontalAlignment.Center;
                path.VerticalAlignment = VerticalAlignment.Center;
                return;
            }
            else return;
            IconLine.FitTo(icon, 21);
            icon.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double side = Math.Max(0, (SlotSize.Width - icon.DesiredSize.Width) / 2 - 1);   // 1: the frame's line
            frame.Margin = new Thickness(0);
            frame.Padding = new Thickness(side, 0, side, 0);
            frame.Height = SlotSize.Height;
            NoShadow(frame);   // the menu bar's shadow under its icons greys thin lines; the panel's own icons have none
            if (frame is MenuItem menuItem) CentreHeader(content, menuItem, icon);
        }

        /// <summary>16 Dec 2026: a menu item's template has room of its own round the header (the search box's 13 DIP on the
        /// right, the camera's icon, shortcut and arrow columns). It pushed the icon off the slot's middle, and an item wider
        /// than the slot was shrunk by its Viewbox. The search box's extra padding goes, and the header's own padding is
        /// set so the icon is in the middle of a slot-wide item.</summary>
        private static void CentreHeader(FrameworkElement content, MenuItem item, FrameworkElement icon)
        {
            if (item.Template?.FindName("ContainerBorder", item) is Border container) container.Padding = new Thickness(0);
            content.UpdateLayout();
            Rect ink = icon is Shape shape ? shape.RenderedGeometry.Bounds : new Rect(icon.RenderSize);
            Point middle = icon.TranslatePoint(new Point(ink.X + ink.Width / 2, ink.Y + ink.Height / 2), content);
            double across = middle.X - content.ActualWidth / 2;
            double down = middle.Y - content.ActualHeight / 2;   // the header sits in a cell, so a margin of t and b moves it (t - b) / 2
            item.Padding = new Thickness(Math.Max(0, item.Padding.Left - across), Math.Max(0, -2 * down), Math.Max(0, item.Padding.Right + across), Math.Max(0, 2 * down));
        }

        private static void NoShadow(DependencyObject at)
        {
            if (at is UIElement e && e.Effect != null) e.Effect = null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) NoShadow(VisualTreeHelper.GetChild(at, i));
        }

        private static readonly Size SlotSize = new Size(44, 40);

        /// <summary>The control channel's "rail" command (16 Dec 2026): opens or closes what a click on the rail item
        /// opens, so each flyout can be pictured. The light/dark and timers buttons are not opened: a click on them
        /// changes the theme or the timers.</summary>
        internal string OpenRailItem(BarObject o, bool open)
        {
            int i = _railObjects.IndexOf(o);
            if (i < 0) return "not on the rail";
            var item = (FrameworkElement)_railItems[i];
            if (First<MenuItem>(item) is MenuItem menu)
            {
                if (menu.IsSubmenuOpen != open) MenuKeyboard.Toggle(menu);
                return "menu";
            }
            if (First<System.Windows.Controls.Primitives.ButtonBase>(item) is System.Windows.Controls.Primitives.ButtonBase button && !Placements.IsPanelButton(o))
            {
                ((System.Windows.Automation.Provider.IInvokeProvider)System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(button)
                    .GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();
                return "button";
            }
            if (o == BarObject.Volume && First<UserControl>(item) is UserControl sound && sound.Content is UIElement hit)
            {
                hit.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left)
                    { RoutedEvent = UIElement.MouseLeftButtonUpEvent, Source = hit });
                return "sound";
            }
            return "no flyout to open";
        }

        private static T First<T>(DependencyObject at) where T : DependencyObject
        {
            if (at is T found) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (First<T>(VisualTreeHelper.GetChild(at, i)) is T inner) return inner;
            return null;
        }

        /// <summary>An object's own right-click menu (the sound item's, for one) opens beside the rail, as the rest do.</summary>
        private static void RailMenuOpening(object sender, ContextMenuEventArgs e)
        {
            for (DependencyObject d = e.OriginalSource as Visual; d is Visual && !ReferenceEquals(d, sender); d = VisualTreeHelper.GetParent(d))
                if (d is FrameworkElement fe && fe.ContextMenu != null) { PanelColumn.Fit(fe.ContextMenu, (FrameworkElement)sender); return; }
        }

        /// <summary>The object of each item of the rail's middle (from <see cref="MiddleStart"/>), in the same order.</summary>
        private readonly List<BarObject> _railObjects = new List<BarObject>();

        /// <summary>The element of each of <see cref="_railObjects"/>; the lines between the groups are not in it.</summary>
        private readonly List<UIElement> _railItems = new List<UIElement>();

        /// <summary>3127A (15 Dec 2026): the thin double line between two groups.</summary>
        private static UIElement GroupLine()
        {
            var line = new Grid { Height = 7, Width = 30, Margin = new Thickness(0, 2, 0, 2), IsHitTestVisible = false };
            foreach (VerticalAlignment edge in new[] { VerticalAlignment.Top, VerticalAlignment.Bottom })
            {
                var rule = new Rectangle { Height = 1, VerticalAlignment = edge };
                rule.SetResourceReference(Shape.FillProperty, "RodaBarLine");
                line.Children.Add(rule);
            }
            return line;
        }

        /// <summary>Where a drop lands (13 Dec 2026, reordering in the rail): on the rail, just before the first item
        /// whose middle is below the pointer, or last; anywhere else in the panel, the item only moves in.</summary>
        private (bool inRail, BarObject? before) RailSpot(DragEventArgs e)
        {
            Point inRail = e.GetPosition(Rail);
            if (inRail.X < 0 || inRail.X > Rail.ActualWidth) return (false, null);
            for (int i = 0; i < _railObjects.Count; i++)
            {
                var child = (FrameworkElement)_railItems[i];
                double middle = child.TranslatePoint(new Point(0, child.ActualHeight / 2), Rail).Y;
                if (inRail.Y < middle) return (true, _railObjects[i]);
            }
            return (true, null);
        }

        /// <summary>How far under the screen's top edge the window begins, below the menu bar and a room's own bar (device
        /// pixels, 3890C), or below the time alone while they are aside for a game; 0 where the menu bar does not lie there.</summary>
        private int _barLinePx;

        private int BarLinePx()
        {
            if (!StatusColumn.UnderBar) return 0;
            System.Windows.Forms.Screen on = System.Windows.Forms.Screen.FromRectangle(_target);
            int bars = on.WorkingArea.Top - on.Bounds.Top;
            if (!ScreenRoles.AreBarsAside(on.DeviceName)) return bars;
            double scale = DpiScale > 0 ? DpiScale : 1;
            return Math.Min(bars, (int)Math.Round(StatusColumn.TimeHeight(bars / scale) * scale) - 1);   // right under the time, which stays (CornerClock)
        }

        /// <summary>The time at the corner is as tall as the menu bar. Where the window begins under that line there is
        /// nothing to keep free; elsewhere the rail's top cell and the content's top line keep clear of the time (2788B,
        /// 2950, 3200).</summary>
        private void FitRailClock()
        {
            System.Windows.Forms.Screen on = System.Windows.Forms.Screen.FromRectangle(_target);
            double scale = DpiScale > 0 ? DpiScale : 1;
            _barLinePx = BarLinePx();
            StatusColumn.SetPanelScreenWidth(on.Bounds.Width / scale);
            double time = StatusColumn.TimeHeight((on.WorkingArea.Top - on.Bounds.Top) / scale);
            RailTop.Height = ContentTop.Height = _barLinePx > 0 ? 0 : time;
            if (_yielded) return;
            _corner.PlaceOn(on.Bounds, time, scale, _barLinePx > 0);
        }

        /// <summary>Once a second (the host's slow timer): the time at the corner; and the bar's line again when the bar
        /// has taken or left its place since the panel was last placed (start-up, a change of edge or of auto-hide).</summary>
        internal void TickRailClock()
        {
            if (!_target.IsEmpty && !_sliding && !_yielded && BarLinePx() != _barLinePx)
            {
                FitRailClock();
                Place();
            }
            _corner.Tick();
        }

        /// <summary>The alerts showing, without those that wait for an answer, which have a number of their own (4262A).</summary>
        private int ShownAlerts => _center.Visible.Count(a => a.WaitingSince == null);

        /// <summary>The number of alerts showing, under the bell, and the amber number of what waits for an answer on it
        /// (4262A); nothing when there are none.</summary>
        private void ShowAlertCount()
        {
            int waiting = _center.Waiting.Count;
            RailWaitingCount.Text = waiting.ToString(CultureInfo.CurrentCulture);
            RailWaiting.Visibility = waiting > 0 ? Visibility.Visible : Visibility.Collapsed;
            RailWaitingTip.Text = waiting == 1 ? "1 question is waiting for you" : $"{waiting} questions are waiting for you";
            RailWaitingTip.Visibility = RailWaiting.Visibility;
            int count = ShownAlerts;
            RailAlertCount.Text = count.ToString(CultureInfo.CurrentCulture);
            RailAlertCount.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowBellLevel();
        }

        private static readonly StateLevel[] BellLevels = { StateLevel.FullAlert, StateLevel.QuietAlert, StateLevel.DoNotDisturb, StateLevel.Presenting };

        private static string LevelName(StateLevel level)
        {
            switch (level)
            {
                case StateLevel.FullAlert: return "Full Alert";
                case StateLevel.QuietAlert: return "Quiet Alert";
                case StateLevel.DoNotDisturb: return "Do not disturb";
                default: return "Presentation Mode";
            }
        }

        private string LevelText(StateLevel level)
        {
            switch (level)
            {
                case StateLevel.FullAlert: return "A new alert toasts as well";
                case StateLevel.QuietAlert: return "Listed and counted, no toast";
                case StateLevel.DoNotDisturb: return BarButtonItem.DndStatusText(_center);
                default: return BarButtonItem.PresentingStatusText();
            }
        }

        private Geometry LevelIcon(StateLevel level)
        {
            string key = level == StateLevel.FullAlert ? "IconBellRinging" : level == StateLevel.QuietAlert ? "IconBell"
                : level == StateLevel.DoNotDisturb ? "IconBellOff" : "IconPresent";
            return (Geometry)FindResource(key);
        }

        /// <summary>16 Dec 2026: the bell shows the level: ringing, plain, struck (amber), or Presentation Mode with the red dot.</summary>
        private void ShowBellLevel()
        {
            StateLevel level = StateButton.LevelOf(_center.Dnd);
            DndIcon.Data = LevelIcon(level);
            DndTitle.Text = LevelName(level);
            DndStatus.Text = LevelText(level);
            DndIcon.SetResourceReference(Shape.StrokeProperty, level == StateLevel.DoNotDisturb ? "RodaIconAmber" : "RodaIconInk");
            Roda.Common.IconFrame.SetSelected(RailAlerts, level == StateLevel.DoNotDisturb || level == StateLevel.Presenting);
            PresentingDot.Fill = AlertItem.Red;
            PresentingDot.Visibility = level == StateLevel.Presenting ? Visibility.Visible : Visibility.Collapsed;
            if (level == StateLevel.Presenting) PresentingDot.BeginAnimation(OpacityProperty, SlowBlink);
            else PresentingDot.BeginAnimation(OpacityProperty, null);
        }

        /// <summary>Power, the rail's last item (16 Dec 2026, the owner: "keep the power button on the rail even when it is
        /// unfolded"): a popup with Sleep, Sign out, Restart and Shut down, each through Roda's confirmation.</summary>
        private void RailPower_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { Name = "PowerMenu" };   // a guide's ring finds it by its name (4261A)
            menu.Items.Add(FlyoutTitleStrip.AsMenuItem("M12 3v8 M6.3 6.8a8 8 0 1 0 11.4 0", "Power"));
            foreach ((string tag, string words) in new[] { ("Sleep", "Sleep"), ("LogOff", "Sign out"), ("Restart", "Restart"), ("ShutDown", "Shut down") })
            {
                var item = new MenuItem { Header = words };
                string command = tag;
                item.Click += (s, args) => CommandRequested?.Invoke(command);
                menu.Items.Add(item);
            }
            PanelColumn.Fit(menu, RailPower);
            MenuKeyboard.Open(menu);
        }

        /// <summary>The bell opens a menu of the four levels, each with its icon and its text, the one now on ticked, and
        /// "Show alerts" under a line (16 Dec 2026).</summary>
        private void RailAlerts_Click(object sender, RoutedEventArgs e)
        {
            StateLevel now = StateButton.LevelOf(_center.Dnd);
            var menu = new ContextMenu();
            foreach (StateLevel level in BellLevels)
            {
                var icon = new Path { Data = LevelIcon(level), StrokeThickness = 1.7, Width = 22, Height = 22, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 10, 0) };
                icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1) });
                var words = new StackPanel();
                words.Children.Add(new TextBlock { Text = LevelName(level), FontWeight = FontWeights.SemiBold });
                words.Children.Add(new TextBlock { Text = LevelText(level), FontSize = RodaFonts.SmallSize, Opacity = 0.7 });
                var tick = new TextBlock { Text = level == now ? "✓" : "", Width = 18, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel { Orientation = Orientation.Horizontal, MinWidth = 250 };
                row.Children.Add(icon);
                row.Children.Add(words);
                row.Children.Add(tick);
                var item = new MenuItem { Header = row };
                AutomationProperties.SetName(item, LevelName(level));
                AutomationProperties.SetHelpText(item, LevelText(level));
                AutomationProperties.SetItemStatus(item, level == now ? Roda.Common.Localization.AutoTranslate.Text("Selected") : "");
                StateLevel picked = level;
                item.Click += (s, args) => { ActionCentreHost.Instance?.ChooseLevel(picked); ShowAlertCount(); };
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            int count = ShownAlerts;
            var show = new MenuItem { Header = count > 0 ? $"Show alerts ({count})" : "Show alerts" };
            show.Click += (s, args) => ShowAlerts();
            menu.Items.Add(show);
            PanelColumn.Fit(menu, RailAlerts);
            MenuKeyboard.Open(menu);
        }

        /// <summary>Opens or closes the panel; a pinned panel stays open with its pin, and shows the alerts
        /// (14 Dec 2026: the bell closed it and dropped the pin).</summary>
        private void ShowAlerts()
        {
            if (!StatusColumn.BellKeepsOpen(IsShown, _options.Pinned)) { ActionCentreHost.Instance?.Toggle(); return; }
            if (!_showHistory) return;
            _showHistory = false;
            Refresh();
        }

    }
}
