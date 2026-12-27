using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Clock;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Roda addition (10 Dec 2026, 2553A): one of the status panel's three buttons (light/dark, timers, do not disturb)
    /// after it was moved to the menu bar. It looks like the menu bar's other buttons (the status panel's own button)
    /// and does what the panel's button does:
    /// light/dark runs Roda's SwitchLightDark command; timers opens the status panel the way the clock's menu does
    /// (ClockHub.ShowTimers: the live cards, or the block when nothing is going), and is amber with a dot while one is
    /// going, a hollow one while it is only paused (2179A); do not disturb switches it by hand and is amber while it
    /// is on, by hand or automatically.
    /// The host is looked up when it is needed, since the menu bar can be built before the status panel starts.
    /// </summary>
    public sealed class BarButtonItem : UserControl
    {
        private readonly BarObject _object;
        private readonly Path _icon;
        private readonly Ellipse _dot;
        private readonly MenuItem _item;
        private AlertCenter _center;

        public BarButtonItem(BarObject o)
        {
            if (!Placements.IsPanelButton(o)) throw new ArgumentException("Not one of the status panel's buttons: " + o, nameof(o));
            _object = o;

            // light/dark is drawn by the icon set (12 Dec 2026); the other two change colour, so they stay paths here
            _icon = o == BarObject.LightDark ? null : BarObjectUi.CreateIcon(o, 18, "MenuItemForeground");
            _dot = new Ellipse
            {
                Width = 5, Height = 5,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -1, -3, 0),
                Visibility = Visibility.Collapsed
            };
            _dot.SetResourceReference(Shape.StrokeProperty, "RodaBarAmber");
            var header = new Grid { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add((UIElement)_icon ?? Roda.Common.IconSets.Icon(Roda.Common.IconSets.LightDarkBar));
            header.Children.Add(_dot);

            _item = new MenuItem { Header = header };
            _item.SetResourceReference(StyleProperty, "RodaMenuItemButtonMenuStyle");
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            ToolTipService.SetPlacement(_item, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            _item.Click += (s, e) => Press();
            Roda.Common.FlatMenuButton.Box(_item);

            var menu = new Menu();
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            menu.Items.Add(_item);
            Content = menu;
            VerticalContentAlignment = VerticalAlignment.Center;

            Loaded += (s, e) => Follow(true);
            Unloaded += (s, e) => Follow(false);
            Refresh();
        }

        public BarObject Object => _object;

        /// <summary>What a click does: the same as the panel's button.</summary>
        internal void Press()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            switch (_object)
            {
                case BarObject.LightDark:
                    host?.RunCommand("SwitchLightDark");
                    break;
                case BarObject.Timers:
                    ClockHub.ShowTimers?.Invoke();
                    break;
                case BarObject.Dnd:
                    if (host != null) host.SetDoNotDisturb(!host.Center.Dnd.Manual);
                    break;
                case BarObject.Presenting:
                    host?.SetPresenting(!host.PresentingByHand);
                    break;
            }
        }

        private void Follow(bool on)
        {
            ActionCentreHost.Started -= OnHostStarted;
            if (_object == BarObject.Timers) ActionCentreHost.Timers.Changed -= OnTimersChanged;
            Watch(null);
            if (!on) return;

            ActionCentreHost.Started += OnHostStarted;
            if (_object == BarObject.Timers) ActionCentreHost.Timers.Changed += OnTimersChanged;
            if (WatchesAlerts) Watch(ActionCentreHost.Instance?.Center);
            Refresh();
        }

        private bool WatchesAlerts => _object == BarObject.Dnd || _object == BarObject.Presenting;

        private void OnHostStarted(object sender, EventArgs e)
        {
            if (WatchesAlerts) Watch(ActionCentreHost.Instance?.Center);
            Refresh();
        }

        private void Watch(AlertCenter center)
        {
            if (_center != null) _center.Changed -= OnCenterChanged;
            _center = center;
            if (_center != null) _center.Changed += OnCenterChanged;
        }

        private void OnCenterChanged(object sender, EventArgs e) => Refresh();

        // the timers can change off the UI thread (their clock); the panel waits for its dispatcher the same way
        private void OnTimersChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(Refresh));

        private void Refresh()
        {
            bool amber = false;
            switch (_object)
            {
                case BarObject.LightDark:
                    _item.ToolTip = "Switch Windows and Roda between light and dark";
                    break;
                case BarObject.Timers:
                    amber = ActionCentreHost.Timers.AnyActive;
                    ShowTimersMark(ActionCentreHost.Timers, _item, _dot);
                    break;
                case BarObject.Dnd:
                    AlertCenter c = ActionCentreHost.Instance?.Center;
                    amber = c != null && DndOn(c.Dnd);
                    var tip = new StackPanel();
                    tip.Children.Add(new TextBlock { Text = "Do not disturb", FontWeight = FontWeights.SemiBold });
                    tip.Children.Add(new TextBlock { Text = c == null ? "Off" : DndStatusText(c) });
                    _item.ToolTip = tip;
                    break;
                case BarObject.Presenting:
                    amber = ActionCentreHost.Instance?.Center.Dnd.Presenting == true;
                    var presentingTip = new StackPanel();
                    presentingTip.Children.Add(new TextBlock { Text = "Presenting", FontWeight = FontWeights.SemiBold });
                    presentingTip.Children.Add(new TextBlock { Text = PresentingStatusText() });
                    _item.ToolTip = presentingTip;
                    break;
            }

            Roda.Common.IconFrame.SetSelected(_item, amber);
            if (_icon == null) { }
            else if (amber) _icon.SetResourceReference(Shape.StrokeProperty, "RodaBarAmber");
            else _icon.SetBinding(Shape.StrokeProperty, new Binding(nameof(Foreground)) { Source = _item });
        }

        /// <summary>The dot on both Timers buttons, filled while something runs and hollow while something is paused and nothing runs
        /// (2179A), and the tooltip, which a screen reader says as the button's name (AccessibleNames).</summary>
        internal static void ShowTimersMark(ClockTimers timers, FrameworkElement button, Ellipse dot)
        {
            bool paused = timers.AnyPaused && !timers.AnyRunning;
            dot.Visibility = timers.AnyActive ? Visibility.Visible : Visibility.Collapsed;
            if (paused) dot.Fill = null;
            else dot.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
            button.ToolTip = !timers.AnyActive ? "Timers, stopwatch and alarms"
                : paused ? "A timer or the stopwatch is paused. Click to see it in the status panel."
                : "A timer or the stopwatch is running. Click to see it in the status panel.";
        }

        /// <summary>Do not disturb is on, by hand or automatically (the button is amber then).</summary>
        public static bool DndOn(DndState s) => s.Any;

        /// <summary>The line under "Do not disturb" in both buttons' tooltips: why it is on and what is held back.</summary>
        public static string DndStatusText(AlertCenter center)
        {
            DndState s = center.Dnd;
            if (s.Fullscreen) return "On automatically: a fullscreen app is running";
            if (s.Manual) return center.HeldCount > 0 ? $"{center.HeldCount} held back; urgent alerts still show" : "Urgent alerts still show";
            return "Off";
        }

        /// <summary>The line under "Presenting" in both buttons' tooltips (3055A).</summary>
        public static string PresentingStatusText()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            if (host == null || !host.Center.Dnd.Presenting) return "Off: alerts show as usual";
            return host.PresentingByHand ? "On: alerts show only as the dot on the arrow" : "On automatically: Windows reports a presentation";
        }
    }
}
