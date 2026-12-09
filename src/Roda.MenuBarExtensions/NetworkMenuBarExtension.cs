// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the network item (NetworkMenu) in the menu bar. 1179B: always in RodaPE; in the desktop build when the
// "Network" tick in Roda Settings is on (it is by default).

using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class NetworkMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal NetworkMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.WiFi;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!RodaShellRole.NetworkItemOn(_settings)) return null;

            // Roda change (5 Dec 2026, 1761, 1775): with the action centre on, Wi-Fi sits in the menu bar OR the panel
            // (the panel by default). The PE has no action centre: unchanged.
            if (BarObjects.PanelOn(_settings))
            {
                if (!BarObjects.InMenuBar(_settings, Roda.ActionCentre.BarObject.WiFi)) return null;
                return BarObjects.ForMenuBar(Roda.ActionCentre.BarObject.WiFi, new NetworkMenu());
            }

            return new NetworkMenu();
        }
    }
}
