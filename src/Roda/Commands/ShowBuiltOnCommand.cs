using System.Collections.Generic;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (27 Dec 2026, 4401A): "What Roda is built on" in the Roda menu: the projects behind Roda. Desktop build only.
    /// </summary>
    public class ShowBuiltOnCommand : IRodaCommand
    {
        public IRodaCommandInfo Info { get; } = new ShowBuiltOnCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            BuiltOnWindow.ShowOne();
            return true;
        }
    }

    public class ShowBuiltOnCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShowBuiltOn";

        public string Description => "Shows the projects Roda is built on.";

        public string Label => AutoTranslate.Text("What Roda is built on");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
