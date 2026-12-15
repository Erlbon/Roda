// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 2789C (12 Dec 2026): "WindowList" opens RodaBar's list of open windows (the status panel's rail had it until 16 Dec 2026).

using System.Collections.Generic;
using Roda.Application.Interfaces;
using Roda.Application.Structs;

namespace Roda.Taskbar
{
    public class WindowListCommand : IRodaCommand
    {
        private readonly IRodaApplication _rodaApplication;
        private readonly WindowListCommandInfo _info = new WindowListCommandInfo();

        public WindowListCommand(IRodaApplication rodaApplication)
        {
            _rodaApplication = rodaApplication;
        }

        public IRodaCommandInfo Info => _info;

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (!RodaBar.HasBars) return false;
            _rodaApplication.Dispatch(() => RodaBar.ToggleWindowList());
            return true;
        }
    }

    public class WindowListCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "WindowList";

        public string Description => "Opens the list of every open window, with full titles.";

        public string Label => "Window list";

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
