// Roda addition (17 Dec 2026, card 3700A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ManagedShell.WindowsTray;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The program icons that belong to one room, in that room's bar (3700A, answer A, the owner 17 Dec 2026). Every icon
    /// is made, each hides itself unless it belongs to this room (SystemTrayIcon.Room), so an icon given a room in the
    /// tray list appears here at once and leaves the other places.
    /// </summary>
    internal sealed class RoomTrayIcons : ItemsControl
    {
        public RoomTrayIcons(string room, NotificationArea area)
        {
            var unpinned = new CollectionContainer();
            var pinned = new CollectionContainer();
            BindingOperations.SetBinding(unpinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.UnpinnedIcons)) { Source = area });
            BindingOperations.SetBinding(pinned, CollectionContainer.CollectionProperty, new Binding(nameof(NotificationArea.PinnedIcons)) { Source = area });
            Focusable = false;
            VerticalAlignment = VerticalAlignment.Center;
            ItemsSource = new CompositeCollection { unpinned, pinned };
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel)));
            ((FrameworkElementFactory)ItemsPanel.VisualTree).SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            var icon = new FrameworkElementFactory(typeof(SystemTrayIcon));
            icon.SetValue(SystemTrayIcon.RoomProperty, room);
            ItemTemplate = new DataTemplate { VisualTree = icon };
        }
    }
}
