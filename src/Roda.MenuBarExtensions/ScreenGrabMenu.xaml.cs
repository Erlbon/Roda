// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The camera item in the menu bar (920A). Every grab goes through ScreenGrabService, so all menu bars share one grabber.

using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.Common.Fanum;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    public partial class ScreenGrabMenu : UserControl
    {
        public ScreenGrabMenu()
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(CameraMenuItem);   // 2360A (7 Dec 2026): opens in the action centre's column
        }

        private void CameraMenuItem_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!(CameraMenuItem.Items[0] is MenuItem first && first.Header is Roda.Common.FlyoutTitleStrip))   // 3150A: the title strip, put in once
                CameraMenuItem.Items.Insert(0, Roda.Common.FlyoutTitleStrip.AsMenuItem("M4 8h3l2-3h6l2 3h3v11H4z M12 10a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7z", "Screen grabber"));
            string folder = ScreenGrabService.LastFolder;
            OpenFolderItem.IsEnabled = !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder);
            var send = ScreenGrabService.ShowSendToAi ? Visibility.Visible : Visibility.Collapsed;
            SendToAiItem.Visibility = send;
            SendToAiSeparator.Visibility = send;
            var text = ScreenGrabService.Readers.Available ? Visibility.Visible : Visibility.Collapsed;
            CopyTextItem.Visibility = text;
            CopyTextSeparator.Visibility = text;
            ReadAsItem.Visibility = text;
            if (text == Visibility.Visible) FillReadAs();
            ScreenGrabService.RefreshReaders();
        }

        // 9 Dec 2026 ("Read as"): Fanum's own reader first (4252A), then Windows' own choice and every reader installed in
        // Windows; the chosen one is ticked.
        private void FillReadAs()
        {
            ReadAsItem.Items.Clear();
            var readers = ScreenGrabService.Readers;
            // a chosen reader that was removed from Windows falls back quietly
            string chosen = readers.List.FirstOrDefault(l => string.Equals(l.Tag, ScreenGrabService.TextLanguage, System.StringComparison.OrdinalIgnoreCase))?.Tag ?? "";
            bool windows = readers.List.Count > 0 && ScreenGrabService.TextLanguage == TextReaders.WindowsReader;
            AddReadAs("Automatic", "", chosen.Length == 0 && !windows);
            if (readers.List.Count == 0) return;
            ReadAsItem.Items.Add(new Separator());
            string windowsName = readers.List.FirstOrDefault(l => l.Tag == readers.Windows)?.Name;
            AddReadAs(string.IsNullOrEmpty(windowsName) ? "Windows' choice" : $"Windows' choice ({windowsName})", TextReaders.WindowsReader, windows);
            foreach (var (tag, name) in readers.List) AddReadAs(name, tag, chosen == tag);
        }

        private void AddReadAs(string header, string tag, bool ticked)
        {
            var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = ticked, Style = (Style)FindResource(typeof(MenuItem)) };
            item.OnTick(() => ScreenGrabService.TextLanguage = tag);
            ReadAsItem.Items.Add(item);
        }

        // Text extractor (9 Dec 2026)
        private void CopyText_Click(object sender, RoutedEventArgs e) => ScreenGrabService.GrabAndReadText(GrabKind.Crop, fromMenu: true);

        // 1979A: Send to AI (Shift held at the click: the list of AI windows; SendToAi.cs reads the key itself)
        private void SendCrop_Click(object sender, RoutedEventArgs e) => ScreenGrabService.GrabAndSend(GrabKind.Crop, fromMenu: true);

        private void SendWindow_Click(object sender, RoutedEventArgs e) => ScreenGrabService.GrabAndSend(GrabKind.Window, fromMenu: true);

        private void SendScreen_Click(object sender, RoutedEventArgs e) => ScreenGrabService.GrabAndSend(GrabKind.Screen, fromMenu: true);

        private void Crop_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Crop, fromMenu: true);

        private void Window_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Window, fromMenu: true);

        private void Screen_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.Screen, fromMenu: true);

        private void AllScreens_Click(object sender, RoutedEventArgs e) => ScreenGrabService.Grab(GrabKind.AllScreens, fromMenu: true);

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            string folder = ScreenGrabService.LastFolder;
            if (!Directory.Exists(folder)) return;
#if RODAPE
            // 1533A: WinPE has no Explorer to open a folder; Dossier, the PE's file manager, opens it (a path on its
            // command line starts its window there)
            string drive = System.Environment.GetEnvironmentVariable("SystemDrive") ?? "X:";
            string dossier = drive + @"\Program Files\Dossier\dossier.exe";
            if (File.Exists(dossier) && ShellHelper.StartProcess(dossier, Roda.Common.FileManagerChoice.QuotedPath(folder))) return;
#endif
            ShellHelper.StartProcess(folder);
        }
    }
}
