using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class ActionCenterMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal ActionCenterMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.ActionCentre;

        public override UserControl StartControl(IMenuBar host)
        {
            // Roda change (5 Dec 2026, 1760A): the button opens Roda's own action centre when it runs (it started
            // just before this); otherwise it falls back to Windows' own Action Center, as before.
            // Roda change (6 Dec 2026, 1900B): the button has its own tick; the panel stays on EnableMenuExtraActionCenter
            if (!_settings.ShowActionCentreButton) return null;
            if (_settings.EnableMenuExtraActionCenter && Roda.ActionCentre.ActionCentreHost.Instance != null)
            {
                return new ActionCenter(host);
            }

            if (_settings.EnableMenuExtraActionCenter && EnvironmentHelper.IsWindows10OrBetter && !EnvironmentHelper.IsAppRunningAsShell)
            {
                return new ActionCenter(host);
            }

            return null;
        }
    }
}
