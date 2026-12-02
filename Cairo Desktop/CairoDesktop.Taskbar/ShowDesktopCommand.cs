// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Card 499 (question 452A, 2 Dec 2026): "ShowDesktop" does what RodaBar's Show-desktop button does: minimise every
// window, and on the second use bring the same ones back. Win+D calls it in the desktop build.

using System.Collections.Generic;
using CairoDesktop.Application.Interfaces;
using CairoDesktop.Application.Structs;

namespace CairoDesktop.Taskbar
{
    public class ShowDesktopCommand : ICairoCommand
    {
        private readonly ICairoApplication _cairoApplication;
        private readonly ShowDesktopCommandInfo _info = new ShowDesktopCommandInfo();

        public ShowDesktopCommand(ICairoApplication cairoApplication)
        {
            _cairoApplication = cairoApplication;
        }

        public ICairoCommandInfo Info => _info;

        public bool Execute(params (string name, object value)[] parameters)
        {
            // No bar open (taskbar switched off): false, so Win+D can fall back to the desktop overlay.
            if (!RodaBar.HasBars) return false;
            // Dispatch is BeginInvoke (asynchronous), so the answer is "sent", not "done".
            _cairoApplication.Dispatch(() => RodaBar.ToggleShowDesktop());
            return true;
        }
    }

    public class ShowDesktopCommandInfo : ICairoCommandInfo
    {
        public string Identifier => "ShowDesktop";

        public string Description => "Minimises every window; a second use brings them back.";

        public string Label => "Show desktop";

        public bool IsAvailable => true;

        public IReadOnlyCollection<CairoCommandParameter> Parameters => null;
    }
}
