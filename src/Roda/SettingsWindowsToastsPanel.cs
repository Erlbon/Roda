// Roda addition (new file, 16 Dec 2026, cards 3270A-3277B): the Status panel page's lines for Windows' notifications.
#if !RODAPE
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Roda.ActionCentre;

namespace Roda
{
    public partial class SettingsUI
    {
        private void buildWindowsToastsGroup()
        {
            var header = new TextBlock { Text = "Windows notifications", FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 8, 5, 2) };
            pnlStatus.Children.Add(header);

            var chkMirror = new CheckBox
            {
                IsChecked = _settings.MirrorWindowsToasts,
                Content = new Label { Content = "Show Windows' notifications in the status panel" }
            };
            chkMirror.Checked += (s, e) => _settings.MirrorWindowsToasts = true;   // not Click: a screen reader's toggle raises none
            chkMirror.Unchecked += (s, e) => _settings.MirrorWindowsToasts = false;
            pnlStatus.Children.Add(chkMirror);

            // 3277B: what Windows said when Roda asked to read its notifications
            string status = WindowsToastAlerts.Status;
            var statusLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 2, 5, 2) };
            statusLine.Children.Add(RowLabel("Windows allows it", 200));
            statusLine.Children.Add(new TextBlock { Text = status.Length == 0 ? "not asked yet" : status, VerticalAlignment = VerticalAlignment.Center });
            statusLine.Children.Add(SmallButton("Windows' notification settings", () =>
                Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true })));
            pnlStatus.Children.Add(statusLine);

            pnlStatus.Children.Add(AppListLine("Leave out these apps", _settings.ToastLeaveOut, v => _settings.ToastLeaveOut = v,
                "App names as Windows shows them, separated by commas (for example: Slack, Windows Security)."));
            pnlStatus.Children.Add(AppListLine("Urgent apps", _settings.ToastUrgentApps, v => _settings.ToastUrgentApps = v,
                "Toasts from these apps count as urgent: they come through do not disturb. Separate names with commas."));

            var chkBanners = new CheckBox
            {
                IsChecked = _settings.ToastHideBanners,
                Content = new Label { Content = "Hide Windows' own banner for these apps (experimental; switching it off puts every app back)" },
                ToolTip = "Uses the per-app banner switch in Windows' notification settings, so a message shows once. Windows can change how it works."
            };
            chkBanners.Checked += (s, e) => _settings.ToastHideBanners = true;
            chkBanners.Unchecked += (s, e) => _settings.ToastHideBanners = false;
            pnlStatus.Children.Add(chkBanners);
        }

        private StackPanel AppListLine(string label, string text, System.Action<string> save, string tip)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            line.Children.Add(RowLabel(label, 200));
            var box = new TextBox { Text = text, Width = 300, ToolTip = tip };
            box.LostFocus += (s, e) => save(box.Text);
            Closing += (s, e) => save(box.Text);   // closing with the cursor still in the box
            line.Children.Add(box);
            return line;
        }
    }
}
#endif
