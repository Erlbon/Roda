// Roda addition (new file, 7 Dec 2026, 2144A). Licensed under the Apache License 2.0.
// The desktop's right-click line for the AI desktop, for the screen under the mouse: "Make this screen a feature
// desktop: AI", or on the AI screen "Stop using this screen for AI". The desktop's menu is Windows' own, so this is
// one flat line where the menu bar's right-click has a submenu. Desktop build only.

#if !RODAPE
using Roda.AiDesktop;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using System.Collections.Generic;
using WinForms = System.Windows.Forms;

namespace Roda.Commands
{
    public class AiScreenCommand : IRodaCommand
    {
        public IRodaCommandInfo Info { get; } = new AiScreenCommandInfo();

        internal static string DeviceUnderMouse() => WinForms.Screen.FromPoint(WinForms.Cursor.Position).DeviceName;

        public bool Execute(params (string name, object value)[] parameters)
        {
            AiDesktopHost.Instance?.DesktopLineClicked(DeviceUnderMouse());
            return true;
        }
    }

    public class AiScreenCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "AiScreen";

        public string Description => "Makes the screen under the mouse the AI desktop, or stops it.";

        public string Label => AiDesktopHost.Instance?.DesktopLineFor(AiScreenCommand.DeviceUnderMouse()) ?? "AI desktop";

        public bool IsAvailable => AiDesktopHost.Instance?.DesktopLineFor(AiScreenCommand.DeviceUnderMouse()) != null;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
#endif
