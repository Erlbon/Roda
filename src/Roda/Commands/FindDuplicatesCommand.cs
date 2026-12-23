using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.MenuBar.FreeSpace;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3293B): "Find duplicates..." in the Roda menu, under "Find files...": Spoke-Aliquid's
    /// duplicates window on the user's own folders (3296A). Desktop build only.
    /// </summary>
    public class FindDuplicatesCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly FindDuplicatesCommandInfo _info = new FindDuplicatesCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            FindDuplicates.Open(null);
            return true;
        }
    }

    public class FindDuplicatesCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "FindDuplicates";

        public string Description => "Finds duplicate files, empty folders and broken files.";

        public string Label => AutoTranslate.Text("Find duplicates...");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
