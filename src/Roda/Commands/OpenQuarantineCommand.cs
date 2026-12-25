using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.MenuBar;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (25 Dec 2026, 4278A): "Quarantine" in the power tools menu: what uninstalled programs left behind and the
    /// user put aside, each with a button that puts it back. Desktop build only.
    /// </summary>
    public class OpenQuarantineCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenQuarantineCommandInfo _info = new OpenQuarantineCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            QuarantineWindow.ShowOne();
            return true;
        }
    }

    public class OpenQuarantineCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenQuarantine";

        public string Description => "Opens the list of what uninstalled programs left behind and you put aside.";

        public string Label => AutoTranslate.Text("Quarantine");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
