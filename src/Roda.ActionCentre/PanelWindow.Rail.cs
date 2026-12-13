// Roda addition (12 Dec 2026, 2788B, 2789C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The rail: the status panel's left 60 DIP, always on screen from the top edge to the bottom edge (2788B). Icons
    /// only, stacked (2789C): the clock on the menu bar's line, the objects placed in the panel, the alerts; at the foot
    /// You, Window list, Show desktop and power, power the last item, in the lower-right corner.
    /// </summary>
    public partial class PanelWindow
    {
        private string _railTime;
        /// <summary>The rail's rectangle on screen (device pixels), open or closed; and its window. The program icons in
        /// the rail tell Windows where they are with it.</summary>
        public System.Drawing.Rectangle RailBounds => new System.Drawing.Rectangle(XFor(IsShown ? 1 : 0), _target.Top, RailPx, _target.Height);

        public IntPtr RailHandle => _hwnd;

        /// <summary>The bars are always-on-top windows too, and they come in front of the rail's ends when they take the
        /// focus or open a popup of their own (the window list lifts its bar with it). Each bar says when its place in
        /// the stacking order changed, and the rail goes back on top.</summary>
        private void KeepRailOnTop()
        {
            StatusColumn.BarRestacked += RaiseRailSoon;
            Closed += (s, e) => StatusColumn.BarRestacked -= RaiseRailSoon;
        }

        /// <summary>Once a second (the host's slow timer): a bar that came in front without saying so (seen at start-up in
        /// the Roda-Test VM) is behind the rail again within a second. Nothing moves when the rail is on top already.</summary>
        internal void KeepRailOnTopTick()
        {
            if (IsVisible) Native.RaiseTopmost(_hwnd);
        }

        /// <summary>After what is going on now (a popup being placed, a window being activated) has finished.</summary>
        private void RaiseRailSoon() => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Native.RaiseTopmost(_hwnd); }),
            System.Windows.Threading.DispatcherPriority.Background);

        /// <summary>Puts the rail's middle together: every object placed in the panel, in <see cref="Placements.All"/>'s
        /// order, one under the other.</summary>
        private void RebuildRail()
        {
            ActionCentreHost host = ActionCentreHost.Instance;
            RailGroup.Children.Clear();
            _railObjects.Clear();
            foreach (BarObject o in host.Placements.In(BarPlace.Panel))
            {
                if (Placements.IsPanelButton(o))
                {
                    Button button = PanelButton(o);
                    if (button == null) continue;
                    button.Margin = SlotMargin;
                    RailGroup.Children.Add(button);
                    _railObjects.Add(o);
                    continue;
                }

                UIElement live = null;
                try { live = host.CreateObject(o); }
                catch (Exception ex) { Debug.WriteLine("Action centre: could not make the " + o + " item: " + ex.Message); }

                // Roda change (7 Dec 2026): an object with nothing behind it (the battery on a PC without one) is not
                // shown; Erlend: "Why are we showing icons with functions we don't have?"
                if (!(live is FrameworkElement content)) continue;
                // the program icons are a column of their own, as tall as there are icons; the rest fit one slot
                var slot = o == BarObject.Tray
                    ? new Border { Width = 56, Margin = SlotMargin, Background = Brushes.Transparent, Child = content }
                    : new Border
                    {
                        Width = 44, Height = 40, Margin = SlotMargin,
                        Background = Brushes.Transparent,
                        Child = new Viewbox { Child = content, StretchDirection = StretchDirection.DownOnly }
                    };
                // an item that hides itself (the mouse and keyboard item while no device answers, 2891) takes its slot along
                slot.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = content });
                BarObjectUi.AttachMoving(slot, o, () => BarPlace.Panel, (obj, place) => host.MoveObject(obj, place),
                                         innerFirst: o == BarObject.Tray);
                RailGroup.Children.Add(slot);
                _railObjects.Add(o);
            }
        }

        /// <summary>The object of each of RailGroup's children, in the same order.</summary>
        private readonly System.Collections.Generic.List<BarObject> _railObjects = new System.Collections.Generic.List<BarObject>();

        /// <summary>Where a drop lands (13 Dec 2026, reordering in the rail): on the rail, just before the first item
        /// whose middle is below the pointer, or last; anywhere else in the panel, the item only moves in.</summary>
        private (bool inRail, BarObject? before) RailSpot(DragEventArgs e)
        {
            Point inRail = e.GetPosition(Rail);
            if (inRail.X < 0 || inRail.X > Rail.ActualWidth) return (false, null);
            double y = e.GetPosition(RailGroup).Y;
            for (int i = 0; i < RailGroup.Children.Count; i++)
            {
                var child = (FrameworkElement)RailGroup.Children[i];
                double middle = child.TranslatePoint(new Point(0, child.ActualHeight / 2), RailGroup).Y;
                if (y < middle) return (true, _railObjects[i]);
            }
            return (true, null);
        }

        /// <summary>The rail's clock line is as tall as the menu bar, so the time sits on the bar's line (2788B).</summary>
        private void FitRailClock()
        {
            System.Drawing.Rectangle screen = System.Windows.Forms.Screen.FromRectangle(_target).Bounds;
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromRectangle(_target).WorkingArea;
            double scale = DpiScale > 0 ? DpiScale : 1;
            RailClock.Height = Math.Max(24, (work.Top - screen.Top) / scale);
        }

        /// <summary>Once a second (the host's slow timer): the rail's time, written again only when the minute turns.</summary>
        internal void TickRailClock()
        {
            DateTime now = DateTime.Now;
            // the culture's short time without AM/PM, so it fits the 60 DIP rail
            string pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Replace("tt", "").Trim();
            string time = now.ToString(pattern, CultureInfo.CurrentCulture);
            if (time == _railTime) return;
            _railTime = time;
            RailTime.Text = time;
            RailClock.ToolTip = now.ToString("D", CultureInfo.CurrentCulture);
        }

        /// <summary>The number of alerts showing, under the bell; nothing when there are none.</summary>
        private void ShowAlertCount()
        {
            int count = _center.Visible.Count;
            RailAlertCount.Text = count.ToString(CultureInfo.CurrentCulture);
            RailAlertCount.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>The clock and the bell: open the panel, or close it.</summary>
        private void RailOpen_Click(object sender, RoutedEventArgs e) => ActionCentreHost.Instance?.Toggle();

        /// <summary>Power, the last item: Sleep, Sign out, Restart and Shut down, each through Roda's confirmation.</summary>
        private void RailPower_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = RailPower, Placement = PlacementMode.Left };
            foreach ((string tag, string words) in new[] { ("Sleep", "Sleep"), ("LogOff", "Sign out"), ("Restart", "Restart"), ("ShutDown", "Shut down") })
            {
                var item = new MenuItem { Header = words, Tag = tag };
                item.Click += Power_Click;
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }
    }
}
