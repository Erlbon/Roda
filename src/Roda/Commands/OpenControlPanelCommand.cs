using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Enums;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenControlPanelCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ICommandService _commandService;
        private readonly Settings _settings;
        private readonly OpenControlPanelCommandInfo _info = new OpenControlPanelCommandInfo();

        public OpenControlPanelCommand(ICommandService commandService, Settings settings)
        {
            _commandService = commandService;
            _settings = settings;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            return _commandService.InvokeCommand(_settings.FoldersOpenDesktopOverlay ? "OpenLocation" : "OpenLocationInWindow", ("Path", ShellFolderPath.ControlPanelFolder.Value));
        }
    }

    public class OpenControlPanelCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenControlPanel";

        public string Description => "Opens the Windows Control Panel.";

        public string Label => DisplayString.sRodaMenu_WindowsControlPanel;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
