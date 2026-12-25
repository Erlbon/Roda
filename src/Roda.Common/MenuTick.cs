// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Roda.Common
{
    public static class MenuTick
    {
        /// <summary>What a menu line with a tick does, once each time the tick changes: by the mouse, a key, or a screen reader's
        /// own toggle, which raises no Click. It waits as WPF's Click does, until the menu has closed.</summary>
        public static void OnTick(this MenuItem line, Action work)
        {
            RoutedEventHandler changed = (s, e) => line.Dispatcher.BeginInvoke(DispatcherPriority.Render, work);
            line.Checked += changed;
            line.Unchecked += changed;
        }
    }
}
