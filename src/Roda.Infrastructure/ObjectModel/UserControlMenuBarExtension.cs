using Roda.Application.Interfaces;
using System.Windows.Controls;

namespace Roda.Infrastructure.ObjectModel
{
    public abstract class UserControlMenuBarExtension : IMenuBarExtension<UserControl>
    {
        public abstract UserControl StartControl(IMenuBar host);

        // Optional as some controls may not need to do anything to stop
        public virtual void StopControl(IMenuBar host, UserControl control) { }

        // Roda addition (6 Dec 2026, 1901C): the item's id in the menu bar's saved order (Roda.Common.MenuBarItemOrder);
        // null for an extension that has none (it keeps its registration place, after the known ones).
        public virtual string ItemId => null;
    }
}