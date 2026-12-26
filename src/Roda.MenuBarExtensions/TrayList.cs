// Roda addition (17 Dec 2026, cards 3707A, 3700A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using ManagedShell.WindowsTray;
using Roda.ActionCentre;
using Roda.Common;
using Roda.FeatureDesktops;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The tray list (3707A, the owner 17 Dec 2026: "We needed to show all icons at one place there, but as long as the icons
    /// are at ONE screen, they do not have to be at the main rail"): every program icon in one popup, each working as on
    /// the rail, with a tick to put it on the rail and a room it belongs to (3700A: that room's bar then shows it, and
    /// the main places do not). Windows' doubles of Roda's own items are left out.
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
            ItemsControl items = Rows(host);
            items.ItemsSource = new CompositeCollection { unpinned, pinned };

            var title = new TextBlock { Text = "Program icons", FontWeight = FontWeights.SemiBold, Margin = new Thickness(15, 10, 15, 8) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "SearchTitleText");
            var head = new Border { Child = title };
            head.SetResourceReference(Border.BackgroundProperty, "SearchTitleBackground");
            var body = new Border
            {
                Child = new ScrollViewer { Content = items, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4), Focusable = false }
            };
            body.SetResourceReference(Border.BackgroundProperty, "SearchResultBackground1");
            var card = new Border { Width = 420, BorderThickness = new Thickness(1), Child = new StackPanel { Children = { head, body } } };
            card.SetResourceReference(Border.BorderBrushProperty, "SearchResultSubtext");
            _popup = new Popup { Placement = PlacementMode.Left, StaysOpen = false, Child = card };
            MenuKeyboard.Follow(_popup);
        }

        public void Toggle(FrameworkElement target)
        {
            _popup.PlacementTarget = target;
            MenuKeyboard.Toggle(_popup);
        }

        /// <summary>The room the icon belongs to; null when it has none, or one that cannot be made (yet), whose bar would never show it.</summary>
        internal static string RoomOf(string key)
        {
            string room = IconRooms.RoomOf(Settings.Instance.TrayRoomIcons, key, trayList: Placements.InPanel(Settings.Instance, BarObject.Tray));
            return FeatureDesktopHost.IsBuilt(room) ? room : null;
        }

        internal static ItemsControl Rows(SystemTray host)
        {
            var row = new FrameworkElementFactory(typeof(TrayRow));
            // a binding: a template throws on a Visual as a plain value, and that took the whole tray off the rail
            row.SetBinding(TrayRow.HostProperty, new Binding { Source = host });
            return new ItemsControl
            {
                Focusable = false,
                ItemTemplate = new DataTemplate { VisualTree = row },
                // one row below the other: the tray's own style for lists (side by side) reaches into the popup
                ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel))),
            };
        }

        /// <summary>A row: the icon, which works as it does anywhere, its title, the room it belongs to, and the tick for
        /// the rail. A double of one of Roda's own items takes no row (a filter does not work on the two lists together).</summary>
        private sealed class TrayRow : Grid
        {
            public static readonly DependencyProperty HostProperty = DependencyProperty.Register("Host", typeof(SystemTray), typeof(TrayRow),
                new PropertyMetadata(null, (d, e) => ((TrayRow)d)._icon.Host = (SystemTray)e.NewValue));

            private readonly SystemTrayIcon _icon = new SystemTrayIcon { InList = true, VerticalAlignment = VerticalAlignment.Center };
            private readonly ComboBox _room = new ComboBox { MinWidth = 96, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            private readonly CheckBox _tick = new CheckBox { Content = "On the rail", VerticalAlignment = VerticalAlignment.Center };
            private bool _loading;

            public TrayRow()
            {
                _room.SetResourceReference(StyleProperty, "RodaComboBox");
                _tick.SetResourceReference(StyleProperty, "RodaCheckBox");
                Margin = new Thickness(4, 2, 4, 2);
                ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                for (int c = 0; c < 4; c++) ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
                name.SetBinding(TextBlock.TextProperty, new Binding(nameof(NotifyIcon.Title)));
                name.SetResourceReference(TextBlock.ForegroundProperty, "SearchTitleText");
                _tick.SetResourceReference(Control.ForegroundProperty, "SearchTitleText");
                _room.ToolTip = "The room whose bar shows this icon";
                _room.Items.Add(new ComboBoxItem { Content = "Main tray", Tag = "" });
                foreach (string kind in FeatureDesktopHost.AllKinds.Where(FeatureDesktopHost.IsBuilt)) _room.Items.Add(new ComboBoxItem { Content = FeatureKinds.DisplayName(kind), Tag = kind });
                Button up = StepButton("Move up", "M6,19 L24,7 L42,19", -1), down = StepButton("Move down", "M6,7 L24,19 L42,7", 1);
                SetColumn(name, 1); SetColumn(up, 2); SetColumn(down, 3); SetColumn(_room, 4); SetColumn(_tick, 5);
                Children.Add(_icon); Children.Add(name); Children.Add(up); Children.Add(down); Children.Add(_room); Children.Add(_tick);

                DataContextChanged += (s, e) => Load();
                _room.SelectionChanged += (s, e) => { if (!_loading) SaveRoom(); };
                RoutedEventHandler tickChanged = (s, e) => { if (!_loading) SaveTick(); };   // not Click: a screen reader's toggle raises none
                _tick.Checked += tickChanged;
                _tick.Unchecked += tickChanged;
            }

            private NotifyIcon Icon => DataContext as NotifyIcon;

            /// <summary>874: the button for the keyboard and for a drag that is not wanted, one place up or down in this list.</summary>
            private Button StepButton(string name, string chevron, int by)
            {
                var line = new System.Windows.Shapes.Path { Data = Geometry.Parse(chevron), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round,
                                                            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = 12, Height = 8 };
                line.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaBarText");
                var button = new Button { Content = line, Width = 22, Height = 22, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = name };
                button.SetResourceReference(StyleProperty, "RodaIconButton");
                System.Windows.Automation.AutomationProperties.SetName(button, Roda.Common.Localization.AutoTranslate.Text(name));
                button.Click += (s, e) => { if (Icon != null) TrayOrder.Current?.Step(Icon, by); };
                return button;
            }

            private void Load()
            {
                NotifyIcon icon = Icon;
                if (icon == null) return;
                Visibility = TrayDoublesNow.IsDouble(icon) ? Visibility.Collapsed : Visibility.Visible;
                string key = TrayRailIcons.KeyOf(icon.Path, icon.Title);
                string room = RoomOf(key) ?? "";
                _loading = true;
                _room.SelectedItem = _room.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == room) ?? _room.Items[0];
                _tick.IsChecked = TrayRailIcons.IsOn(Settings.Instance.TrayRailOff, key);
                _tick.IsEnabled = room == "";   // an icon that belongs to a room is not on the rail
                _loading = false;
            }

            private void SaveRoom()
            {
                NotifyIcon icon = Icon;
                if (icon == null) return;
                string room = (string)((ComboBoxItem)_room.SelectedItem)?.Tag ?? "";
                Settings.Instance.TrayRoomIcons = IconRooms.With(Settings.Instance.TrayRoomIcons, TrayRailIcons.KeyOf(icon.Path, icon.Title), room);
                _tick.IsEnabled = room == "";
            }

            private void SaveTick()
            {
                NotifyIcon icon = Icon;
                if (icon == null) return;
                Settings.Instance.TrayRailOff = TrayRailIcons.With(Settings.Instance.TrayRailOff, TrayRailIcons.KeyOf(icon.Path, icon.Title), _tick.IsChecked == true);
            }
        }
    }
}
