// Roda addition (13 Dec 2026, ROADMAP 1643A, 2920A-2927A): Clipboard history settings, its own part page since 3010A (desktop build only).
#if !RODAPE
using Roda.Common;
using Roda.Places;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    public partial class SettingsUI
    {
        private void buildClipboardGroup()
        {
            pnlClipboard.Children.Clear();

            var chkEnable = new CheckBox
            {
                IsChecked = _settings.EnableClipboardHistory,
                Content = new Label { Content = "Keep clipboard history (text, images, and copied files)" }
            };
            chkEnable.Checked += (s, e) => _settings.EnableClipboardHistory = true;   // not Click: a screen reader's toggle raises none
            chkEnable.Unchecked += (s, e) => _settings.EnableClipboardHistory = false;
            pnlClipboard.Children.Add(chkEnable);

            var chkPointer = new CheckBox
            {
                IsChecked = _settings.ClipboardPopupAtPointer,
                Content = new Label { Content = "Open the pop-up near the pointer when using the shortcut" }
            };
            chkPointer.Checked += (s, e) => _settings.ClipboardPopupAtPointer = true;
            chkPointer.Unchecked += (s, e) => _settings.ClipboardPopupAtPointer = false;
            pnlClipboard.Children.Add(chkPointer);

            // Max items row
            var maxRow = new StackPanel { Orientation = Orientation.Horizontal };
            maxRow.Children.Add(RowLabel("Maximum unpinned items", 180));
            int[] maxValues = { 100, 200, 500, 1000 };
            var cboMax = new ComboBox { Width = 140, IsEditable = false };
            foreach (int v in maxValues) cboMax.Items.Add(new ComboBoxItem { Content = $"{v}", Tag = v });
            int maxIdx = Array.IndexOf(maxValues, _settings.ClipboardMaxItems);
            cboMax.SelectedIndex = maxIdx >= 0 ? maxIdx : 1;
            cboMax.SelectionChanged += (s, e) =>
            {
                if (cboMax.SelectedItem is ComboBoxItem item && item.Tag is int val)
                    _settings.ClipboardMaxItems = val;
            };
            maxRow.Children.Add(cboMax);
            pnlClipboard.Children.Add(maxRow);

            // Retention days row
            var daysRow = new StackPanel { Orientation = Orientation.Horizontal };
            daysRow.Children.Add(RowLabel("Keep unpinned items for", 180));
            (int Days, string Label)[] dayChoices =
            {
                (7, "7 days"),
                (30, "30 days"),
                (90, "90 days"),
                (0, "Never expire")
            };
            var cboDays = new ComboBox { Width = 140, IsEditable = false };
            int dayIdx = 1;
            for (int i = 0; i < dayChoices.Length; i++)
            {
                cboDays.Items.Add(new ComboBoxItem { Content = dayChoices[i].Label, Tag = dayChoices[i].Days });
                if (dayChoices[i].Days == _settings.ClipboardRetentionDays) dayIdx = i;
            }
            cboDays.SelectedIndex = dayIdx;
            cboDays.SelectionChanged += (s, e) =>
            {
                if (cboDays.SelectedItem is ComboBoxItem item && item.Tag is int val)
                    _settings.ClipboardRetentionDays = val;
            };
            daysRow.Children.Add(cboDays);
            pnlClipboard.Children.Add(daysRow);

            // Privacy flags checkbox
            var chkPrivacy = new CheckBox
            {
                IsChecked = _settings.ClipboardHonorPrivacyFlags,
                Content = new Label { Content = "Honour Windows privacy flags (skip private clipboard entries)" }
            };
            chkPrivacy.Checked += (s, e) => _settings.ClipboardHonorPrivacyFlags = true;
            chkPrivacy.Unchecked += (s, e) => _settings.ClipboardHonorPrivacyFlags = false;
            pnlClipboard.Children.Add(chkPrivacy);

            // Excluded apps row
            var exclRow = new StackPanel { Orientation = Orientation.Horizontal };
            exclRow.Children.Add(RowLabel("Excluded apps", 180));
            var txtExcluded = new TextBox
            {
                Text = _settings.ClipboardExcludedApps,
                Width = 300,
                ToolTip = "Comma-separated process names skipped by clipboard history (for example: KeePass, KeePassXC, Bitwarden, 1Password)."
            };
            txtExcluded.LostFocus += (s, e) => _settings.ClipboardExcludedApps = txtExcluded.Text;
            exclRow.Children.Add(txtExcluded);
            pnlClipboard.Children.Add(exclRow);

            // Open folder button
            var folderRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 4, 5, 4) };
            folderRow.Children.Add(SmallButton("Open clipboard folder", () =>
            {
                try
                {
                    Directory.CreateDirectory(RodaFolder.Clipboard);
                    Process.Start(new ProcessStartInfo { FileName = RodaFolder.Clipboard, UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ManagedShell.Common.Logging.ShellLogger.Warning($"Clipboard settings: could not open folder: {ex.Message}");
                }
            }));
            pnlClipboard.Children.Add(folderRow);
        }
    }
}
#endif
