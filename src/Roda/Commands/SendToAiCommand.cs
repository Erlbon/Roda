// Roda addition (new file, 7 Dec 2026, 1980C). Licensed under the Apache License 2.0.
// "Send to AI" on the right-click menu of files and folders in Places and on the desktop: the path goes to the AI
// window used last (Shift held at the click: pick the window). SendToAi.cs does the sending. Desktop build only.

#if !RODAPE
using ManagedShell.ShellFolders;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Infrastructure.ObjectModel;
using System.Collections.Generic;
using System.Windows.Input;

namespace Roda.Commands
{
    public class SendToAiCommand : IRodaCommand
    {
        public IRodaCommandInfo Info { get; } = new SendToAiCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            string path = null;
            foreach (var parameter in parameters)
                if (parameter.name == "Path" && parameter.value is string p) path = p;
            if (string.IsNullOrEmpty(path)) return false;
            bool pick = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            SendToAi.SendFiles(new[] { path }, pick);
            return true;
        }
    }

    public class SendToAiCommandInfo : IRodaShellItemCommandInfo
    {
        public string Identifier => "SendToAi";

        public string Description => "Sends a file's path or the file itself to the AI window used last (Shift held: pick the window).";

        public string Label => "Send to AI";

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters { get; } = new List<RodaCommandParameter>
        {
            new RodaCommandParameter { Name = "Path", Description = "The file or folder to send", IsRequired = true },
        };

        public string LabelForShellItem(ShellItem item) => "Send to AI";

        public bool IsAvailableForShellItem(ShellItem item) => item != null && item.IsFileSystem && !string.IsNullOrEmpty(item.Path);
    }
}
#endif
