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

        /// <summary>The front program's name, bold, at the end of the left side (1925A). The tick is
        /// EnableFrontProgramMenu, on by default.</summary>
        private void setupFrontProgramMenu()
        {
#if !RODAPE
            if (_frontProgramMenu == null)
            {
                _frontProgramMenu = new FrontProgramMenu(Screen.DeviceName);
                FlatMenuButton.Apply(_frontProgramMenu.Root);
                _frontMenu.Items.Add(_frontProgramMenu.Root);   // 2612B: right of the desktop button
            }
            _frontProgramMenu.SetWanted(_settings.EnableFrontProgramMenu);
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
