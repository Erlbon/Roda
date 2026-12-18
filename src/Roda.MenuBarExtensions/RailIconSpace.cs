// Roda addition (14 Dec 2026, 3061, 3062, 3064A, 3065A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.ActionCentre;
using Roda.Common;
using ManagedShell.WindowsTray;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The program icons on the status panel's rail (3062, Erlend 14 Dec 2026: "Make a big white one up and down that uses
    /// the rail space. One on each side of the allotted icon space, they scroll the space up and down. Inside the space, we
    /// do two rows of icons"): two icons side by side in a space as tall as the rail leaves, with a chevron above and below,
    /// as wide as the rail, only while the icons do not all fit (3064A). A click scrolls two rows, the mouse wheel one. A
    /// balloon scrolls its icon into view; an icon out of view that changes puts an amber dot on the chevron that points to
    /// it, until it is scrolled into view (3065A). Only the icons the person put on the rail show (3707A); the first cell is
    /// the tray list's button, which opens every icon, with the same dot for the ones that are not on the rail.
    /// </summary>
    internal sealed class RailIconSpace : Panel
    {
        private const double RowHeight = 30;
        private const double ChevronHeight = 34;
        private const int RowsPerClick = 2;

        private readonly Button _up, _down;
        private readonly Ellipse _upDot, _downDot, _listDot;
        private readonly Button _listButton;
        private readonly ScrollViewer _scroll;
        private readonly ItemsControl _items;
        private readonly HashSet<NotifyIcon> _watched = new HashSet<NotifyIcon>();
        private readonly HashSet<NotifyIcon> _changedOutOfView = new HashSet<NotifyIcon>();
        private int _rows, _shown, _offset;

        /// <summary>Raised when icons come or go.</summary>
        public event Action ItemsChanged;

        public RailIconSpace(NotificationArea area, Style chevron, SystemTray host)
        {
            // bound, as the menu bar's rows are: the area makes its lists when it starts, which can be after the rail
            var unpinned = new CollectionContainer();
            var pinned = new CollectionContainer();
            BindingOperations.SetBinding(unpinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.UnpinnedIcons)) { Source = area });
            BindingOperations.SetBinding(pinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.PinnedIcons)) { Source = area });
            // 3707A: the tray list's button is the first cell of the space. Icons not chosen for the rail collapse
            // themselves (SystemTrayIcon), so they give their place up and are still watched for the dot below
            (_listButton, _listDot) = ListButton(chevron);
            var list = new TrayList(area, host);
            _listButton.Click += (s, e) => OpenList(list);
            Menu = RailMenu(area, () => OpenList(list));
            _items = new ItemsControl
            {
                Focusable = false,
                ItemsSource = new CompositeCollection { _listButton, unpinned, pinned },
                ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(TwoColumns)))
            };
            ((INotifyCollectionChanged)_items.Items).CollectionChanged += (s, e) => { Watch(); ItemsChanged?.Invoke(); };
            _scroll = new ScrollViewer
            {
                Content = _items, Focusable = false, CanContentScroll = false,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            (_up, _upDot) = Chevron(chevron, "M6,19 L24,7 L42,19", "Scroll the program icons up", -RowsPerClick);
            (_down, _downDot) = Chevron(chevron, "M6,7 L24,19 L42,7", "Scroll the program icons down", RowsPerClick);
            Children.Add(_up);
            Children.Add(_scroll);
            Children.Add(_down);
            Background = Brushes.Transparent;   // the space between the icons takes the press that moves the whole set (1765)
            PreviewMouseWheel += (s, e) =>
            {
                if (_rows <= _shown) return;
                ScrollBy(e.Delta > 0 ? -1 : 1);
                e.Handled = true;
            };
            Unloaded += (s, e) => { foreach (NotifyIcon icon in _watched) icon.PropertyChanged -= Icon_PropertyChanged; _watched.Clear(); };
            Loaded += (s, e) => Watch();
        }

        /// <summary>The menu of a right-click on the rail (Erlend, 18 Dec 2026, option A): each program icon as a tick for
        /// being on the rail, the tray list, and the two swaps. Made each time it opens, for the icons there are then.</summary>
        public ContextMenu Menu { get; }

        private void OpenList(TrayList list)
        {
            _listDot.Visibility = Visibility.Collapsed;
            list.Open(_listButton);
        }

        private static ContextMenu RailMenu(NotificationArea area, Action openList)
        {
            var menu = new ContextMenu();
            menu.Opened += (s, e) =>
            {
                menu.Items.Clear();
                foreach (NotifyIcon icon in area.UnpinnedIcons.OfType<NotifyIcon>().Concat(area.PinnedIcons.OfType<NotifyIcon>()).Where(i => !TrayDoublesNow.IsDouble(i)))
                {
                    string key = TrayRailIcons.KeyOf(icon.Path, icon.Title);
                    var item = new MenuItem { Header = icon.Title, IsCheckable = true, StaysOpenOnClick = true,
                                              IsChecked = TrayRailIcons.IsOn(Settings.Instance.TrayRailOff, key) };
                    item.Click += (s2, e2) => Settings.Instance.TrayRailOff = TrayRailIcons.With(Settings.Instance.TrayRailOff, key, item.IsChecked);
                    menu.Items.Add(item);
                }
                if (menu.Items.Count > 0) menu.Items.Add(new Separator());
                var all = new MenuItem { Header = "All program icons…" };
                all.Click += (s2, e2) => openList();
                var panels = new MenuItem { Header = "Swap left and right panels" };
                panels.Click += (s2, e2) => Settings.Instance.SwapPanelSides = !Settings.Instance.SwapPanelSides;
                var bars = new MenuItem { Header = "Swap top and bottom bars" };
                bars.Click += (s2, e2) => Settings.Instance.SwapBarEdges();
                menu.Items.Add(all);
                menu.Items.Add(new Separator());
                menu.Items.Add(panels);
                menu.Items.Add(bars);
            };
            return menu;
        }

        /// <summary>True while there are program icons at all.</summary>
        public bool HasItems => _items.Items.OfType<NotifyIcon>().Any();

        /// <summary>3707A: one button that opens the tray list, with an amber dot while an icon that is not on the rail
        /// has changed or shown a balloon since the list was last opened.</summary>
        private static (Button, Ellipse) ListButton(Style style)
        {
            var glyph = new Path { Data = Geometry.Parse("M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z"), Stretch = Stretch.Uniform,
                                   Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            glyph.SetResourceReference(Shape.FillProperty, "RodaBarText");
            var dot = new Ellipse { Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                                    Margin = new Thickness(0, 2, 2, 0), Visibility = Visibility.Collapsed };
            dot.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
            var grid = new Grid();
            grid.Children.Add(glyph);
            grid.Children.Add(dot);
            var button = new Button { Style = style, Content = grid, ToolTip = "All program icons", Height = RowHeight };
            System.Windows.Automation.AutomationProperties.SetName(button, "All program icons");
            return (button, dot);
        }

        private (Button, Ellipse) Chevron(Style style, string data, string name, int by)
        {
            var line = new Path { Data = Geometry.Parse(data), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round,
                                  StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                                  HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            // white on the dark themes, as decided; the themes' text colour, so it still shows on the light ones
            line.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            var dot = new Ellipse { Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                                    Margin = new Thickness(0, 4, 3, 0), Visibility = Visibility.Collapsed };
            dot.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
            var grid = new Grid();
            grid.Children.Add(line);
            grid.Children.Add(dot);
            var button = new Button { Style = style, Content = grid, ToolTip = name };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            button.Click += (s, e) => ScrollBy(by);
            return (button, dot);
        }

        protected override Size MeasureOverride(Size available)
        {
            double width = double.IsInfinity(available.Width) ? 56 : available.Width;
            _scroll.Measure(new Size(width, double.PositiveInfinity));   // every row: what the icons need
            _rows = (int)Math.Round(_scroll.DesiredSize.Height / RowHeight);
            (int shown, bool chevrons, double height) = RailLayout.Space(available.Height, _rows, RowHeight, ChevronHeight);
            _shown = shown;
            _offset = RailLayout.Scroll(_offset, 0, _rows, _shown);
            _up.Measure(new Size(width, chevrons ? ChevronHeight : 0));
            _down.Measure(new Size(width, chevrons ? ChevronHeight : 0));
            _scroll.Measure(new Size(width, shown * RowHeight));
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            bool chevrons = _rows > _shown && _shown > 0;
            double y = 0;
            _up.Arrange(chevrons ? new Rect(0, 0, final.Width, ChevronHeight) : new Rect());
            if (chevrons) y += ChevronHeight;
            _scroll.Arrange(new Rect(0, y, final.Width, _shown * RowHeight));
            y += _shown * RowHeight;
            _down.Arrange(chevrons ? new Rect(0, y, final.Width, ChevronHeight) : new Rect());
            double target = _offset * RowHeight;
            if (Math.Abs(_scroll.VerticalOffset - target) > 0.5) _scroll.ScrollToVerticalOffset(target);
            _up.IsEnabled = _offset > 0;
            _down.IsEnabled = _offset < RailLayout.MaxOffset(_rows, _shown);
            return final;
        }

        private void ScrollBy(int rows)
        {
            _offset = RailLayout.Scroll(_offset, rows, _rows, _shown);
            InvalidateArrange();
            ShowDots();
        }

        /// <summary>3065A: a balloon from this icon brings it into view.</summary>
        public void ShowIcon(NotifyIcon icon)
        {
            if (OffTheRail(icon)) { _listDot.Visibility = Visibility.Visible; return; }   // 3707A: a balloon from the list
            int row = RowOf(icon);
            if (row < 0) return;
            _offset = RailLayout.OffsetShowing(row, _offset, _rows, _shown);
            InvalidateArrange();
            ShowDots();
        }

        /// <summary>The icon's row in the space, or -1 when it is not shown (a double of Roda's own, 3061).</summary>
        private int RowOf(NotifyIcon icon) =>
            _items.ItemContainerGenerator.ContainerFromItem(icon) is UIElement cell && VisualTreeHelper.GetParent(cell) is TwoColumns panel
                ? panel.RowOf(cell) : -1;

        private bool InView(int row) => row >= _offset && row < _offset + _shown;

        /// <summary>Follows each icon's picture: a change out of view lights the dot toward it (3065A).</summary>
        private void Watch()
        {
            var now = new HashSet<NotifyIcon>(_items.Items.OfType<NotifyIcon>());
            foreach (NotifyIcon gone in _watched.Where(i => !now.Contains(i)).ToList())
            {
                gone.PropertyChanged -= Icon_PropertyChanged;
                _watched.Remove(gone);
                _changedOutOfView.Remove(gone);
            }
            foreach (NotifyIcon added in now.Where(i => _watched.Add(i))) added.PropertyChanged += Icon_PropertyChanged;
            ShowDots();
        }

        private void Icon_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(NotifyIcon.Icon) || !(sender is NotifyIcon icon)) return;
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => Icon_PropertyChanged(sender, e))); return; }
            if (OffTheRail(icon)) { _listDot.Visibility = Visibility.Visible; return; }   // 3707A
            int row = RowOf(icon);
            if (row < 0 || InView(row)) return;
            _changedOutOfView.Add(icon);
            ShowDots();
        }

        /// <summary>3707A: an icon that is in the tray list only (not a double of Roda's own item, which is nowhere).</summary>
        private static bool OffTheRail(NotifyIcon icon)
        {
            string key = TrayRailIcons.KeyOf(icon.Path, icon.Title);
            return !TrayDoublesNow.IsDouble(icon)
                && !TrayRoomIcons.Visible(false, null, true, TrayRoomIcons.RoomOf(Settings.Instance.TrayRoomIcons, key), TrayRailIcons.IsOn(Settings.Instance.TrayRailOff, key));
        }

        private void ShowDots()
        {
            bool above = false, below = false;
            foreach (NotifyIcon icon in _changedOutOfView.ToList())
            {
                int row = RowOf(icon);
                if (row < 0 || InView(row)) { _changedOutOfView.Remove(icon); continue; }
                if (row < _offset) above = true;
                else below = true;
            }
            _upDot.Visibility = above ? Visibility.Visible : Visibility.Collapsed;
            _downDot.Visibility = below ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>The icons two side by side, row by row. An icon that hides itself (Windows' double of an item Roda
        /// shows, 1761) gives its place up: it left an empty slot, and two of them were the rail's gap (3061).</summary>
        internal sealed class TwoColumns : Panel
        {
            public TwoColumns() => Background = Brushes.Transparent;

            private int _rows = -1;

            private static bool Shown(UIElement child) => child.Visibility != Visibility.Collapsed && child.DesiredSize.Height > 0;

            protected override Size MeasureOverride(Size available)
            {
                double cell = (double.IsInfinity(available.Width) ? 56 : available.Width) / RailLayout.Columns;
                int shown = 0;
                foreach (UIElement child in InternalChildren)
                {
                    child.Measure(new Size(cell, RowHeight));
                    if (Shown(child)) shown++;
                }
                int rows = RailLayout.RowsNeeded(shown);
                // the scroll viewer between keeps its height whatever the rows, so the space is told itself
                if (rows != _rows && _rows >= 0) FindSpace()?.InvalidateMeasure();
                _rows = rows;
                return new Size(cell * RailLayout.Columns, rows * RowHeight);
            }

            private RailIconSpace FindSpace()
            {
                DependencyObject d = this;
                while (d != null && !(d is RailIconSpace)) d = VisualTreeHelper.GetParent(d);
                return d as RailIconSpace;
            }

            protected override Size ArrangeOverride(Size final)
            {
                double cell = final.Width / RailLayout.Columns;
                int k = 0;
                foreach (UIElement child in InternalChildren)
                {
                    if (!Shown(child)) { child.Arrange(new Rect()); continue; }
                    child.Arrange(new Rect(k % RailLayout.Columns * cell, k / RailLayout.Columns * RowHeight, cell, RowHeight));
                    k++;
                }
                return final;
            }

            /// <summary>The row of a cell, counting only the icons shown; -1 for one that is not shown.</summary>
            public int RowOf(UIElement cell)
            {
                int k = 0;
                foreach (UIElement child in InternalChildren)
                {
                    if (!Shown(child)) continue;
                    if (ReferenceEquals(child, cell)) return k / RailLayout.Columns;
                    k++;
                }
                return -1;
            }
        }
    }
}
