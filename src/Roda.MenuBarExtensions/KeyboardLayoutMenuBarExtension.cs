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
            // Roda change (7 Dec 2026): with the action centre on, the item sits in the panel (the default) OR the menu
            // bar, like Wi-Fi and volume (1761). The PE has no action centre: unchanged.
            if (BarObjects.PanelOn(Settings.Instance))
            {
                if (!BarObjects.InMenuBar(Settings.Instance, Roda.ActionCentre.BarObject.Keyboard)) return null;
                return BarObjects.ForMenuBar(Roda.ActionCentre.BarObject.Keyboard, new KeyboardLayoutMenu());
            }
            return new KeyboardLayoutMenu();
        }
    }
}
