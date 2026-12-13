// Roda addition (13 Dec 2026, 2881B). Licensed under the Apache License 2.0.
// Registers the mouse and keyboard item (MouseMenu) in the menu bar, as KeyboardLayoutMenuBarExtension does for the
// keyboard layout item: in the status panel by default, on the menu bar when moved there (1761). The desktop build only.

using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class MouseMenuBarExtension : UserControlMenuBarExtension
    {
        public override string ItemId => MenuBarItemOrder.Mouse;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!Settings.Instance.EnableMenuExtraMouse) return null;
            if (BarObjects.PanelOn(Settings.Instance))
            {
                if (!BarObjects.InMenuBar(Settings.Instance, Roda.ActionCentre.BarObject.Mouse)) return null;
                return BarObjects.ForMenuBar(Roda.ActionCentre.BarObject.Mouse, new MouseMenu());
            }
            return new MouseMenu();
        }
    }
}
