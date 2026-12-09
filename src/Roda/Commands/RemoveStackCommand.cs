using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Infrastructure.ObjectModel;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.ShellFolders;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Commands
{
    public class RemoveStackCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly RemoveStackCommandInfo _info = new RemoveStackCommandInfo();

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

            StacksManager.Instance.RemoveLocation(path);

            return true;
        }
    }

    public class RemoveStackCommandInfo : IRodaShellItemCommandInfo, IRodaShellFolderCommandInfo
    {
        public string Identifier => "RemoveStack";

        public string Description => "Removes the specified folder as a stack.";

        public string Label => DisplayString.sInterface_RemoveFromStacks;

        public bool IsAvailable => true;

        private List<RodaCommandParameter> _parameters = new List<RodaCommandParameter>()
        {
            new RodaCommandParameter {
                Name = "Path",
                Description = "Location to remove as a stack",
                IsRequired = true
            }
        };

        public IReadOnlyCollection<RodaCommandParameter> Parameters => _parameters;

        public string LabelForShellFolder(ShellFolder folder)
        {
            return Label;
        }

        public string LabelForShellItem(ShellItem item)
        {
            return Label;
        }

        public bool IsAvailableForShellItem(ShellItem item)
        {
            if (!item.IsNavigableFolder)
            {
                return false;
            }
            return StacksManager.Instance.StackLocations.Any(location => location.Path == item.Path);
        }

        public bool IsAvailableForShellFolder(ShellFolder folder)
        {
            return StacksManager.Instance.StackLocations.Any(location => location.Path == folder.Path);
        }
    }
}
