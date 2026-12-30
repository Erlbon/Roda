using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3194A): the "Change board" entry in Programs: the board of a project's change cards
    /// (Idea, Decided, Building, Built, Released), kept in that project's board.json. Desktop build only.
    /// </summary>
    public class OpenChangeBoardCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenChangeBoardCommandInfo _info = new OpenChangeBoardCommandInfo();
        private readonly Settings _settings;

        public OpenChangeBoardCommand(Settings settings)
        {
            _settings = settings;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            BoardWindow.ShowOne(_settings);
            return true;
        }
    }

    public class OpenChangeBoardCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenChangeBoard";

        public string Description => "Opens the change board.";

        public string Label => AutoTranslate.Text("Change board...");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
