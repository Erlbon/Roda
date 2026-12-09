using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class ShowFilePropertiesCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ShowFilePropertiesCommandInfo _info = new ShowFilePropertiesCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            string path = "";

            foreach (var parameter in parameters)
            {
                switch (parameter.name)
                {
                    case "Path":
                        if (parameter.value is string _path)
                        {
                            path = _path;
                        }
                        break;
                }
            }

            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            return ShellHelper.ShowFileProperties(path);
        }
    }

    public class ShowFilePropertiesCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShowFileProperties";

        public string Description => "Opens the properties window for the given file path.";

        public string Label => DisplayString.sInterface_Properties;

        public bool IsAvailable => true;

        private List<RodaCommandParameter> _parameters = new List<RodaCommandParameter>()
        {
            new RodaCommandParameter {
                Name = "Path",
                Description = "File path to show properties for",
                IsRequired = true
            }
        };

        public IReadOnlyCollection<RodaCommandParameter> Parameters => _parameters;
    }
}
