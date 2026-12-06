using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class ShowRunDialogCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ShowRunDialogCommandInfo _info = new ShowRunDialogCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            ShellHelper.ShowRunDialog(DisplayString.sRun_Title, DisplayString.sRun_Info);
            return true;
        }
    }

    public class ShowRunDialogCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShowRunDialog";

        public string Description => "Opens the Run dialog window.";

        public string Label => DisplayString.sRodaMenu_Run;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
