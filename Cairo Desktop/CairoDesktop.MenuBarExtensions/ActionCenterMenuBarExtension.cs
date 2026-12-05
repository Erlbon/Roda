using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using System.Windows.Controls;

namespace CairoDesktop.MenuBarExtensions
{
    class ActionCenterMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal ActionCenterMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        public override UserControl StartControl(IMenuBar host)
        {
            // Roda change (5 Dec 2026, 1760A): the button opens Roda's own action centre when it runs (it started
            // just before this); otherwise it falls back to Windows' own Action Center, as before.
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
