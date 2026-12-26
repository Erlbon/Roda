#if !RODAPE
using ManagedShell.Common.Helpers;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (25 Dec 2026, 1859A): "Start Explorer for this session" in the Roda menu, while Roda is the shell: Roda
    /// ends and its watchdog starts Explorer. The Shell value stays, so Roda is the shell again at the next sign-in.
    /// </summary>
    public class StartExplorerCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly IRodaApplication _rodaApplication;
        private readonly StartExplorerCommandInfo _info = new StartExplorerCommandInfo();

        public StartExplorerCommand(IRodaApplication rodaApplication)
        {
            _rodaApplication = rodaApplication;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            RodaMessage.ShowOkCancel(
                AutoTranslate.Text("Roda closes and Windows' own desktop and taskbar take its place. Your programs stay open. Roda is your desktop again the next time you sign in."),
                _info.Label, RodaMessageImage.Default, AutoTranslate.Text("Start Explorer"), DisplayString.sInterface_Cancel,
                async result =>
                {
                    if (result != true) return;
                    if (await Task.Run(Watchdog.StartExplorerAfterRoda)) _rodaApplication.ExitRoda();
                    else RodaMessage.Show(AutoTranslate.Text("Explorer cannot be started from here now, so Roda stays."), _info.Label, RodaMessageImage.Error);
                });
            return true;
        }
    }

    public class StartExplorerCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "StartExplorer";

        public string Description => "Closes Roda and starts Explorer as the desktop until you sign out.";

        public string Label => AutoTranslate.Text("Start Explorer for this session");

        public bool IsAvailable => EnvironmentHelper.IsAppRunningAsShell;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
#endif
