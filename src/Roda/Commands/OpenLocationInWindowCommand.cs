using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using ManagedShell.ShellFolders;
using System;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenLocationInWindowCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly IDesktopManager _desktopManager;
        private readonly Settings _settings;
        private readonly OpenLocationInWindowCommandInfo _info = new OpenLocationInWindowCommandInfo();

        public OpenLocationInWindowCommand(IDesktopManager desktopManager, Settings settings)
        {
            _desktopManager = desktopManager;
            _settings = settings;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            string path = null;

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

            _desktopManager.IsOverlayOpen = false;

            var args = Environment.ExpandEnvironmentVariables(path);
            var filename = Environment.ExpandEnvironmentVariables(_settings.FileManager);

            // 121B, 123A (Dossier's Explorer mode): Dossier opens as Explorer and takes This PC and the Recycle Bin;
            // a place it cannot show (Control Panel...) goes to Windows' Explorer whatever the setting says.
            if (FileManagerChoice.IsDossier(filename))
            {
                string target = FileManagerChoice.DossierTarget(args);
                if (target != null)
                    return ShellHelper.StartProcess(filename, FileManagerChoice.DossierArguments(target));
                filename = Environment.ExpandEnvironmentVariables(FileManagerChoice.Explorer);
            }

            return ShellHelper.StartProcess(filename, FileManagerChoice.Arguments(filename, args));
        }
    }

    public class OpenLocationInWindowCommandInfo : IRodaShellFolderCommandInfo
    {
        public string Identifier => "OpenLocationInWindow";

        public string Description => "Opens the specified location in a new window.";

        public string Label => DisplayString.sStacks_OpenInNewWindow;

        public bool IsAvailable => true;

        private List<RodaCommandParameter> _parameters = new List<RodaCommandParameter>()
        {
            new RodaCommandParameter {
                Name = "Path",
                Description = "Path to open",
                IsRequired = true
            }
        };

        public IReadOnlyCollection<RodaCommandParameter> Parameters => _parameters;

        public string LabelForShellFolder(ShellFolder folder)
        {
            return Label;
        }

        public bool IsAvailableForShellFolder(ShellFolder folder)
        {
            return IsAvailable;
        }
    }
}
