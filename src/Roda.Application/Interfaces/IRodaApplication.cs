using System;
using System.Collections.Generic;

namespace Roda.Application.Interfaces
{
    public interface IRodaApplication
    {
        List<IMenuItem> RodaMenu { get; }

        List<IShellExtension> Extensions { get; }

        List<IMenuBarExtension> MenuBarExtensions { get; }

        List<IMenuItem> Places { get; }

        string AppVersion { get; }
        
        bool IsShuttingDown { get; }

        void ExitRoda();

        // RodaPE change (2 Dec 2026, card 421): false when the new copy could not be started (this copy keeps running)
        bool RestartRoda();

        int Run();

        void Dispatch(Action action);
    }
}