using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.WindowsTray;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class SystemTrayMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly NotificationArea _notificationArea;
        private readonly Settings _settings;

        internal SystemTrayMenuBarExtension(NotificationArea notificationArea, Settings settings)
        {
            _notificationArea = notificationArea;
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Tray;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!_settings.EnableSysTray)
            {
                return null;
            }
            if (Roda.ActionCentre.Placements.InPanel(_settings, Roda.ActionCentre.BarObject.Tray)) return null;   // in the status panel's rail

            SystemTray tray = new SystemTray(host, _notificationArea, _settings);
            // 13 Dec 2026: moved here from the status panel, it moves back the same two ways; the icons keep their clicks
            return BarObjects.PanelOn(_settings) ? BarObjects.ForMenuBar(Roda.ActionCentre.BarObject.Tray, tray, innerFirst: true) : tray;
        }

        public override void StopControl(IMenuBar host, UserControl control)
        {
            if ((control as SystemTray ?? control?.Content as SystemTray) is SystemTray tray)
            {
                tray.Host = null;
            }
        }
    }
}