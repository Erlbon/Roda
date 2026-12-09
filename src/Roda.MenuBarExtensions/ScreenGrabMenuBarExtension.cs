// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the camera item (ScreenGrabMenu) in the menu bar when the "Screen grabber" tick in Settings is on (it is
// by default). Both builds.

using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class ScreenGrabMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        internal ScreenGrabMenuBarExtension(Settings settings)
        {
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Camera;

        public override UserControl StartControl(IMenuBar host)
        {
            // Roda change (6 Dec 2026, 1900B): the camera item has its own tick; EnableScreenGrabber still gates the keys
            if (!_settings.EnableScreenGrabber || !_settings.EnableMenuExtraScreenGrab) return null;
            return new ScreenGrabMenu();
        }
    }
}
