// Roda addition (16 Dec 2026, 3181A). Licensed under the Apache License 2.0.
// Registers the CPU and RAM item (MeterMenu) in the menu bar: off by default, switched on in the menu bar items list.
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

        public override UserControl StartControl(IMenuBar host) => Settings.Instance.EnableMenuExtraMeter ? new MeterMenu() : null;
    }
}
