// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The camera item in the menu bar (920A). Every grab goes through ScreenGrabService, so all menu bars share one grabber.

using ManagedShell.Common.Helpers;
using Roda.ScreenGrab;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace CairoDesktop.MenuBarExtensions
{
    public partial class ScreenGrabMenu : UserControl
    {
        public ScreenGrabMenu()
        {
            InitializeComponent();
        }

        private void CameraMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            string folder = ScreenGrabService.LastFolder;
            OpenFolderItem.IsEnabled = !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder);
        }

        private void Crop_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Crop, fromMenu: true);

        private void Window_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Window, fromMenu: true);

        private void Screen_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Screen, fromMenu: true);

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            string folder = ScreenGrabService.LastFolder;
            if (Directory.Exists(folder)) ShellHelper.StartProcess(folder);
        }
    }
}
