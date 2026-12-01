// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Registers the keyboard layout item (KeyboardLayoutMenu) in the menu bar, like VolumeMenuBarExtension does for volume.

using CairoDesktop.Application.Interfaces;
using CairoDesktop.Infrastructure.ObjectModel;
using System.Windows.Controls;

namespace CairoDesktop.MenuBarExtensions
{
    class KeyboardLayoutMenuBarExtension : UserControlMenuBarExtension
    {
        public override UserControl StartControl(IMenuBar host)
        {
            return new KeyboardLayoutMenu();
        }
    }
}
