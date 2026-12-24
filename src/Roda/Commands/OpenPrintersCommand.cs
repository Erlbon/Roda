using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (24 Dec 2026, 4277A): "Printers" in the power tools menu: the printers, which one is the default, and what
    /// waits at each, with Pause and Cancel. Desktop build only.
    /// </summary>
    public class OpenPrintersCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenPrintersCommandInfo _info = new OpenPrintersCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            PrintersWindow.ShowOne();
            return true;
        }
    }

    public class OpenPrintersCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenPrinters";

        public string Description => "Opens the list of printers and what waits at each.";

        public string Label => AutoTranslate.Text("Printers");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
