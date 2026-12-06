using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class VolumeMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;
        private Volume _volume;

        internal VolumeMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Volume;

        public override UserControl StartControl(IMenuBar host)
        {
            // Roda change (5 Dec 2026): with the action centre on, volume follows its place (PlacedMenuBarExtension)
            if (BarObjects.PanelOn(_settings)) return null;

            if (!_settings.EnableMenuExtraVolume ||!EnvironmentHelper.IsWindows10OrBetter || !EnvironmentHelper.IsAppRunningAsShell)
                return null;

            _volume = new Volume();
            return _volume;
        }
    }
}