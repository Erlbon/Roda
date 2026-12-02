using System;
using System.Collections.Generic;

namespace CairoDesktop.Application.Interfaces
{
    public interface ICairoApplication
    {
        List<IMenuItem> CairoMenu { get; }

        List<IShellExtension> Extensions { get; }

        List<IMenuBarExtension> MenuBarExtensions { get; }

        List<IMenuItem> Places { get; }

        string AppVersion { get; }
        
        bool IsShuttingDown { get; }

        void ExitCairo();

        // RodaPE change (2 Dec 2026, card 421): false when the new copy could not be started (this copy keeps running)
        bool RestartCairo();

        int Run();

        void Dispatch(Action action);
    }
}