// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the network item (NetworkMenu) in the menu bar. 1179B: always in RodaPE; in the desktop build when the
// "Network" tick in Roda Settings is on (it is by default).

using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace CairoDesktop.MenuBarExtensions
{
    class NetworkMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal NetworkMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        public override UserControl StartControl(IMenuBar host)
        {
            if (!RodaShellRole.NetworkItemOn(_settings)) return null;
            return new NetworkMenu();
        }
    }
}
