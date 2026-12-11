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
        private bool _isLoaded;
        private DispatcherTimer _volumeIconTimer;

        public Volume()
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(miOpenVolume);   // 2360A (7 Dec 2026): opens in the action centre's column
        }

        // RodaPE change (2 Dec 2026, card 418): the audio query had no error handling (it crashed the PE on 28 Nov).
        // On the first failure the timer stops, the item hides itself and one line is logged.
        private bool _failed;

        private void VolumeIcon_Tick()
        {
            if (_failed)
            {
                return;
            }

            try
            {
                UpdateVolumeIcon();
            }
            catch (Exception e)
            {
                _failed = true;
                _volumeIconTimer?.Stop();
                _volumeIconTimer = null;
                Visibility = Visibility.Collapsed;
                ShellLogger.Warning($"Volume: hiding the volume item, the audio service could not be read: {e.Message}");
            }
        }

        private void UpdateVolumeIcon()
        {
            // W8, 2594A (11 Dec 2026): drawn, in four states (muted, off, low, full) chosen by StatusIcons.StateFor
            bool muted = VolumeHelper.IsVolumeMuted();
            ShowState(StatusIcons.StateFor(muted, muted ? 1 : VolumeHelper.GetMasterVolume()));
        }

        private VolumeState? _shown;

        private void ShowState(VolumeState state)
        {
            if (_shown == state) return;
            _shown = state;
            imgOpenVolume.Data = Geometry.Parse(StatusIcons.VolumePath(state));
        }

        private void miOpenVolume_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("sndvol.exe", "-f " + (int)(((ushort)(System.Windows.Forms.Cursor.Position.X / DpiHelper.DpiScaleAdjustment)) | (uint)((int)ActualHeight << 16)));
        }

        private void miOpenSoundSettings_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("mmsys.cpl");
        }

        private void miOpenVolumeMixer_Click(object sender, RoutedEventArgs e)
        {
            ShellHelper.StartProcess("sndvol.exe", "-T " + (int)(((ushort)(System.Windows.Forms.Cursor.Position.X / DpiHelper.DpiScaleAdjustment)) | (uint)((int)ActualHeight << 16)));
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isLoaded)
            {
                return;
            }

            VolumeIcon_Tick();

            if (_failed)
            {
                return;
            }

            _volumeIconTimer = new DispatcherTimer(new TimeSpan(0, 0, 0, 2), DispatcherPriority.Background, delegate
            {
                VolumeIcon_Tick();
            }, Dispatcher);

            _isLoaded = true;
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            if (!_isLoaded)
            {
                return;
            }

            _volumeIconTimer?.Stop();
            _volumeIconTimer = null;

            _isLoaded = false;
        }
    }
}
