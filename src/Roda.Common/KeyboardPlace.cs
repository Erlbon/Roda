// Roda addition (25 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.Common
{
    public static class KeyboardPlace
    {
        /// <summary>Runs a redraw that clears <paramref name="panel"/> and builds its controls anew, and puts the keyboard back on the
        /// control in the same place, if it was on one in the panel. Otherwise it stays on a control that is gone, and no key works.</summary>
        public static void Keep(Panel panel, Action redraw)
        {
            int[] place = PlaceOf(panel, Keyboard.FocusedElement as Visual);
            redraw();
            if (place != null) At(panel, place)?.Focus();
        }

        /// <summary>The child numbers from the panel down to the element, or null if the element is not inside it.</summary>
        private static int[] PlaceOf(Visual panel, Visual element)
        {
            var place = new List<int>();
            for (Visual at = element; at != panel; )
            {
                if (at == null || !(VisualTreeHelper.GetParent(at) is Visual parent)) return null;
                int i = 0;
                while (VisualTreeHelper.GetChild(parent, i) != at) i++;
                place.Insert(0, i);
                at = parent;
            }
            return place.ToArray();
        }

        private static UIElement At(Visual panel, int[] place)
        {
            DependencyObject at = panel;
            foreach (int i in place)
            {
                if (i >= VisualTreeHelper.GetChildrenCount(at)) return null;
                at = VisualTreeHelper.GetChild(at, i);
            }
            return at as UIElement;
        }
    }
}
