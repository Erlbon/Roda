// Roda addition (7 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>
    /// The menu bar's icons on the right (and the same items inside the action centre) are flat: no frame or fill until
    /// the pointer is on them, and pushed (the menus' open look) only while their menu is open. Erlend, 7 Dec 2026:
    /// "Better to keep all flat default, and then show as pushed when they are selected". The left menus (Roda,
    /// Programs, Places, Machines, Settings, Desktop and the stacks) were left framed on 7 Dec; since 10 Dec 2026
    /// (2590A, the UX review) they are flat at rest too.
    /// </summary>
    public static class FlatMenuButton
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MenuItem, object> _applied = new();

        public static void Apply(MenuItem item)
        {
            if (item == null) return;
            if (_applied.TryGetValue(item, out _)) return;   // an item built again from a template is wired once
            _applied.Add(item, null);
            if (item.IsLoaded) Update(item);
            item.Loaded += (s, e) => Update(item);
            item.MouseEnter += (s, e) => Update(item);
            item.MouseLeave += (s, e) => Update(item);
            item.SubmenuOpened += (s, e) => Update(item);
            item.SubmenuClosed += (s, e) => Update(item);
        }

        private static void Update(MenuItem item)
        {
            if (!(item.Template?.FindName("Border", item) is Border b)) return;
            if (item.IsSubmenuOpen)
            {
                b.SetResourceReference(Border.BackgroundProperty, "MenuHeaderPressedGradient");
                b.SetResourceReference(Border.BorderBrushProperty, "MenuHeaderButtonOpenBorder");
            }
            else if (item.IsMouseOver)
            {
                b.SetResourceReference(Border.BackgroundProperty, "MenuHeaderHoverBackground");
                b.SetResourceReference(Border.BorderBrushProperty, "MenuHeaderButtonHoverBorder");
            }
            else
            {
                b.Background = Brushes.Transparent;
                b.BorderBrush = Brushes.Transparent;
            }
        }
    }
}
