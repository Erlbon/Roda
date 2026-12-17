using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.Common;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class Volume : UserControl
    {
        // Roda change (11 Dec 2026, cards 887 and 888, 2705A): the menu bar's speaker (status panel off, and RodaPE) is the
        // same item as the status panel's: the same popup, the same four drawings that follow Windows' volume events
        // (no 2 s timer, no sndvol.exe -f), the wheel (2 %, Shift 1 %), a middle click that mutes. The right-click menu
        // (Sound settings, Volume mixer) stays. RodaPE change (2 Dec 2026, card 418): a failure never crashes, the
        // speaker is dimmed and tries again with Windows' next sound-device event.
        private readonly VolumeSurface _surface;

        public Volume()
        {
            InitializeComponent();
            _surface = new VolumeSurface(this,
                (state, muted) => { imgOpenVolume.Data = Geometry.Parse(StatusIcons.VolumePath(state)); imgOpenVolume.Opacity = muted ? 0.55 : 1; },
                tip => { miOpenVolume.ToolTip = tip; System.Windows.Automation.AutomationProperties.SetName(miOpenVolume, tip); },
                available => miOpenVolume.Opacity = available ? 1 : 0.45,
                miOpenVolume);
            FlatMenuButton.Apply(miOpenVolume);
        }

        private void miOpenSoundSettings_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("mmsys.cpl");
        }

        private void miOpenVolumeMixer_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("sndvol.exe", "-T " + (int)(((ushort)(System.Windows.Forms.Cursor.Position.X / DpiHelper.DpiScaleAdjustment)) | (uint)((int)ActualHeight << 16)));
        }

        private void miOpenVolume_Click(object sender, RoutedEventArgs e)
        {
            _surface.Toggle();   // 2705A: the same popup as the status panel's, in place of sndvol.exe -f
        }
    }
}
