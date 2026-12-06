// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the keyboard layout item (KeyboardLayoutMenu) in the menu bar, like VolumeMenuBarExtension does for volume.

using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class KeyboardLayoutMenuBarExtension : UserControlMenuBarExtension
    {
        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Keyboard;

        public override UserControl StartControl(IMenuBar host)
        {
            // Roda change (6 Dec 2026, 1900B): its own tick in the "Menu bar items" list
            if (!Settings.Instance.EnableMenuExtraKeyboardLayout) return null;
            return new KeyboardLayoutMenu();
        }
    }
}
