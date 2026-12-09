using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers; // This using is required when running as release
using System.Collections.Generic;

namespace Roda.Commands
{
    public class ExitRodaCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly IRodaApplication _rodaApplication;
        private readonly ExitRodaCommandInfo _info = new ExitRodaCommandInfo();

        public ExitRodaCommand(IRodaApplication rodaApplication) {
            _rodaApplication = rodaApplication;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            RodaMessage.ShowOkCancel(DisplayString.sExitRoda_Info, DisplayString.sExitRoda_Title,
                RodaMessageImage.Default, DisplayString.sExitRoda_ExitRoda, DisplayString.sInterface_Cancel,
                result =>
                {
                    if (result == true)
                    {
                        if (KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.ShiftKey))
                        {
                            _rodaApplication?.RestartRoda();
                        }
                        else
                        {
                            _rodaApplication?.ExitRoda();
                        }
                    }
                });

            return _rodaApplication != null;
        }
    }

    public class ExitRodaCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ExitRoda";

        public string Description => "Opens the Exit Roda window.";

        public string Label => DisplayString.sRodaMenu_ExitRoda;

#if DEBUG
        public bool IsAvailable => true;
#else
        public bool IsAvailable => !EnvironmentHelper.IsAppRunningAsShell;
#endif

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
