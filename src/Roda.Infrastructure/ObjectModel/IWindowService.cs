using System;
using System.Collections.Generic;
using ManagedShell.AppBar;

namespace Roda.Infrastructure.ObjectModel
{
    public interface IWindowService : IDisposable
    {
        List<RodaAppBarWindow> Windows { get; }

        void Register();

        void HandleScreenAdded(AppBarScreen screen);

        void RefreshWindows(WindowManagerEventArgs args);

        void HandleScreenRemoved(string screenDeviceName);
    }
}
