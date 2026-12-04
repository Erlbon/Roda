// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the camera item (ScreenGrabMenu) in the menu bar when the "Screen grabber" tick in Settings is on (it is
// by default). Desktop build only for now.

using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace CairoDesktop.MenuBarExtensions
{
    class ScreenGrabMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal ScreenGrabMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        public override UserControl StartControl(IMenuBar host)
        {
            if (!_settings.EnableScreenGrabber) return null;
            return new ScreenGrabMenu();
        }
    }
}
