// Roda addition (16 Dec 2026, 3181A). Licensed under the Apache License 2.0.
// Registers the CPU and RAM item (MeterMenu) in the menu bar: off by default, switched on in the menu bar items list. It
// starts in the menu bar and moves to the status panel's rail by right-click or drag, as the mouse item does (1761).
// The desktop build only.

using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class MeterMenuBarExtension : UserControlMenuBarExtension
    {
        public override string ItemId => MenuBarItemOrder.Meter;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!Settings.Instance.EnableMenuExtraMeter) return null;
            if (BarObjects.PanelOn(Settings.Instance))
            {
                if (!BarObjects.InMenuBar(Settings.Instance, Roda.ActionCentre.BarObject.Meter)) return null;
                return BarObjects.ForMenuBar(Roda.ActionCentre.BarObject.Meter, new MeterMenu());
            }
            return new MeterMenu();
        }
    }
}
