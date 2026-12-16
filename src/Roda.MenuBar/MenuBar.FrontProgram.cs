// Roda addition (10 Dec 2026, 1925A). Licensed under the Apache License 2.0, like the rest of this tree. The front
// program's name on the menu bar, on the screen where its window is; desktop build only.
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;

namespace Roda.MenuBar
{
    public partial class MenuBar
    {
#if !RODAPE
        private FrontProgramMenu _frontProgramMenu;
#endif

        /// <summary>The front program's name as the desktop button's name part (1925A, 3160A). Made with the desktop
        /// button (setupDesktopMenu). The tick is EnableFrontProgramMenu, on by default.</summary>
        private void setupFrontProgramMenu()
        {
#if !RODAPE
            _frontProgramMenu?.SetWanted(_settings.EnableFrontProgramMenu);
#endif
        }

        private void closeFrontProgramMenu()
        {
#if !RODAPE
            _frontProgramMenu?.Detach();
#endif
        }
    }
}
