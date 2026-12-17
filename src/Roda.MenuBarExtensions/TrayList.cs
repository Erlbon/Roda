// Roda addition (17 Dec 2026, card 3707A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using ManagedShell.WindowsTray;
using Roda.Common;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The tray list (3707A, Erlend 17 Dec 2026: "We needed to show all icons at one place there, but as long as the icons
    /// are at ONE screen, they do not have to be at the main rail"): every program icon in one popup, each working as on the
    /// rail, with a tick to put it on the rail or take it off. Windows' doubles of Roda's own items are left out.
    /// </summary>
    internal sealed class TrayList
    {
        private readonly Popup _popup;

        public TrayList(NotificationArea area, SystemTray host)
        {
            // bound, as the rail's own list is: the area makes its lists when it starts
            var unpinned = new CollectionContainer();
            var pinned = new CollectionContainer();
            BindingOperations.SetBinding(unpinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.UnpinnedIcons)) { Source = area });
            BindingOperations.SetBinding(pinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.PinnedIcons)) { Source = area });
            var items = new ItemsControl
            {
                Focusable = false,
                ItemsSource = new CompositeCollection { unpinned, pinned },
                ItemTemplate = Row(host),
            };
            items.Items.Filter = o => !(o is NotifyIcon icon) || !TrayDoublesNow.IsDouble(icon);

            var title = new TextBlock { Text = "Program icons", FontWeight = FontWeights.SemiBold, Margin = new Thickness(15, 10, 15, 8) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "SearchTitleText");
            var head = new Border { Child = title };
            head.SetResourceReference(Border.BackgroundProperty, "SearchTitleBackground");
            var body = new Border
            {
                Child = new ScrollViewer { Content = items, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4) }
            };
            body.SetResourceReference(Border.BackgroundProperty, "SearchResultBackground1");
            var card = new Border { Width = 300, BorderThickness = new Thickness(1), Child = new StackPanel { Children = { head, body } } };
            card.SetResourceReference(Border.BorderBrushProperty, "SearchResultSubtext");
            _popup = new Popup { Placement = PlacementMode.Left, StaysOpen = false, Child = card };
        }

        public void Open(FrameworkElement target)
        {
            _popup.PlacementTarget = target;
            _popup.IsOpen = true;
        }

        /// <summary>A row: the icon, which works as it does anywhere, its title, and the tick for the rail.</summary>
        private static DataTemplate Row(SystemTray host)
        {
            var icon = new FrameworkElementFactory(typeof(SystemTrayIcon));
            icon.SetValue(SystemTrayIcon.HostProperty, host);
            icon.SetValue(SystemTrayIcon.InListProperty, true);
            icon.SetValue(Grid.ColumnProperty, 0);
            icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding(nameof(NotifyIcon.Title)));
            name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            name.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            name.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 0));
            name.SetResourceReference(TextBlock.ForegroundProperty, "SearchTitleText");
            name.SetValue(Grid.ColumnProperty, 1);

            var tick = new FrameworkElementFactory(typeof(CheckBox));
            tick.SetValue(ContentControl.ContentProperty, "On the rail");
            tick.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            tick.SetValue(Grid.ColumnProperty, 2);
            tick.SetResourceReference(Control.ForegroundProperty, "SearchTitleText");
            tick.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler(TickLoaded));

            var grid = new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 2, 4, 2));
            foreach (GridLength width in new[] { new GridLength(34), new GridLength(1, GridUnitType.Star), GridLength.Auto })
            {
                var column = new FrameworkElementFactory(typeof(ColumnDefinition));
                column.SetValue(ColumnDefinition.WidthProperty, width);
                grid.AppendChild(column);
            }
            grid.AppendChild(icon);
            grid.AppendChild(name);
            grid.AppendChild(tick);
            return new DataTemplate { VisualTree = grid };
        }

        private static void TickLoaded(object sender, RoutedEventArgs e)
        {
            var box = (CheckBox)sender;
            if (!(box.DataContext is NotifyIcon icon)) return;
            string key = TrayRailIcons.KeyOf(icon.Path, icon.Title);
            box.IsChecked = TrayRailIcons.IsOn(Settings.Instance.TrayRailIcons, key);
            box.Click += (s, args) =>
                Settings.Instance.TrayRailIcons = TrayRailIcons.With(Settings.Instance.TrayRailIcons, key, box.IsChecked == true);
        }
    }
}
