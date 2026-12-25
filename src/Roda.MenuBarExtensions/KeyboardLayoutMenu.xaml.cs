// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Code for the menu-bar keyboard layout item. The work is in KeyboardLayoutService.

using ManagedShell.Common.Logging;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class KeyboardLayoutMenu : UserControl
    {
        private List<KeyboardLayoutInfo> _layouts;
        private DispatcherTimer _timer;
        private IntPtr _lastHkl = IntPtr.Zero;
        private KeyboardLayoutInfo _current;
        private bool _switching;

        public KeyboardLayoutMenu()
        {
            InitializeComponent();
            if (!File.Exists(ScreenKeyboardPath)) screenKeyboard.Visibility = Visibility.Collapsed;
            Roda.Common.PanelColumn.Follow(KeyboardMenu);   // 2360A (7 Dec 2026): opens in the action centre's column
#if !RODAPE
            // 2890C (13 Dec 2026): the keyboard alone, the width of the other status icons; the code is not on the bar
            keyboardIcon.Visibility = Visibility.Visible;
            smallKeyboardIcon.Visibility = Visibility.Collapsed;
            layoutText.Visibility = Visibility.Collapsed;
            // 14 Dec 2026 (W10): with no code on the bar, the layout is read when its words are about to be seen (the
            // tooltip here, the list in SubmenuOpened), not every 700 ms
            KeyboardMenu.ToolTipOpening += (s, e) => UpdateCurrent(false);
#endif
        }

        /// <summary>The list, read once (registry + DLLs present + font check). Null-safe: an empty list on error.</summary>
        internal List<KeyboardLayoutInfo> Layouts
        {
            get
            {
                if (_layouts == null)
                {
                    try { _layouts = KeyboardLayoutService.GetAvailableLayouts(); }
                    catch (Exception ex)
                    {
                        ShellLogger.Error($"Keyboard: could not read the layout list: {ex.Message}");
                        _layouts = new List<KeyboardLayoutInfo>();
                    }
                    ShellLogger.Info($"Keyboard: {_layouts.Count} layouts available");
                }
                return _layouts;
            }
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateCurrent(true);
#if RODAPE
            // The PE shows the layout's code on the bar, and Windows has no event for a layout switched inside another
            // program's window: a check every 700 ms stays there, cheap when nothing changed.
            _timer?.Stop();
            _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(700), DispatcherPriority.Background, (s, a) => UpdateCurrent(false), Dispatcher);
#endif
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _timer?.Stop();
            _timer = null;
        }

        /// <summary>Shows the layout of the window being typed in. Cheap when nothing changed.</summary>
        private void UpdateCurrent(bool force)
        {
            IntPtr hkl = KeyboardLayoutService.GetForegroundLayout();
            if (!force && hkl == _lastHkl) return;
            _lastHkl = hkl;

            // RodaPE change (2 Dec 2026, card 435): until the list is first opened, only the current layout is read
            // (one registry key); the full list (registry, DLL checks, font scan) is built on first open.
            _current = _layouts == null ? KeyboardLayoutService.DescribeHkl(hkl) : KeyboardLayoutService.FindByHkl(Layouts, hkl);
            if (_current != null)
            {
                layoutText.Text = _current.ShortLabel;
                KeyboardMenu.ToolTip = AutoTranslate.Text($"Keyboard: {_current.Name}. Click to change.");
                currentText.Text = $"Now: {_current.Name}  ({_current.WpeutilCode}). Click a layout to switch.";
            }
            else
            {
                string lang = ((ushort)(hkl.ToInt64() & 0xFFFF)).ToString("X4");
                layoutText.Text = lang;
                string layoutCode = hkl.ToInt64().ToString("X8");
                KeyboardMenu.ToolTip = AutoTranslate.Text($"Keyboard: layout {layoutCode}. Click to change.");
                currentText.Text = $"Now: layout {layoutCode} (not in the list). Click a layout to switch.";
            }
        }

        private void KeyboardMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, KeyboardMenu)) return;
            // step logging (1 Dec 2026): opening the list took the bars away in the PE; the last step logged shows where
            // RodaPE change (2 Dec 2026, card 434A): these step lines are at Debug level now (off unless the log level is Debug)
            ShellLogger.Debug("Keyboard: list opening");
            statusText.Visibility = Visibility.Collapsed;
            searchStr.Text = "";
            ApplyFilter();
            ShellLogger.Debug($"Keyboard: list filled ({lstLayouts.Items.Count} rows)");
            UpdateCurrent(true);
            if (_current != null) lstLayouts.SelectedItem = _current;
            ShellLogger.Debug("Keyboard: current layout selected: " + (_current?.Klid ?? "(none)"));
            // The PE crash (1 Dec 2026) was the theme font, not the focus: WPF FailFast in FontFamily.get_FirstFontFamily
            // when the search box measured itself with Calibri missing and no Arial (fixed in Themes\Ianitor.xaml + the
            // build's 3g). Once the list is drawn: scroll to the current layout and put the cursor in the search box.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!KeyboardMenu.IsSubmenuOpen) return;
                if (_current != null) lstLayouts.ScrollIntoView(_current);
                searchStr.Focusable = true;
                searchStr.Focus();
                Keyboard.Focus(searchStr);
                ShellLogger.Debug("Keyboard: list drawn");
            }), DispatcherPriority.Background);
        }

        private void searchStr_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ShellLogger.Debug("Keyboard: search box focused");
        }

        private void ApplyFilter()
        {
            string q = searchStr.Text;
            // 14 Dec 2026 (the owner: "we do not have to show 10 languages we do not need"): on the desktop the list shows the
            // layouts Windows has loaded for you until something is typed; the search finds every layout. The PE, where
            // any layout may be the one, shows them all.
            List<KeyboardLayoutInfo> shown = string.IsNullOrEmpty(q) && !KeyboardLayoutService.IsWinPE
                ? KeyboardLayoutService.InUse(Layouts)
                : Layouts.Where(l => KeyboardLayoutService.Matches(l, q)).ToList();
            if (shown.Count == 0 && string.IsNullOrEmpty(q)) shown = Layouts;
            lstLayouts.ItemsSource = shown;
            searchHint.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
            searchHint.Text = $"Search all {Layouts.Count} layouts: name, language or code";
            if (shown.Count > 0) lstLayouts.SelectedIndex = 0;
            if (Layouts.Count == 0) ShowStatus("No keyboard layouts found (registry key or DLLs missing).");
            else if (shown.Count == 0) ShowStatus($"No layout matches \"{q}\".");
            else statusText.Visibility = Visibility.Collapsed;
        }

        private void searchStr_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Text = "";
            searchStr.Focus();
        }

        private void searchStr_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            int count = lstLayouts.Items.Count;
            switch (e.Key)
            {
                case Key.Down:
                case Key.Up:
                case Key.PageDown:
                case Key.PageUp:
                    if (count == 0) break;
                    int step = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : e.Key == Key.PageDown ? 8 : -8;
                    int i = Math.Max(0, Math.Min(count - 1, lstLayouts.SelectedIndex + step));
                    lstLayouts.SelectedIndex = i;
                    lstLayouts.ScrollIntoView(lstLayouts.SelectedItem);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    if (lstLayouts.SelectedItem is KeyboardLayoutInfo sel) SwitchTo(sel);
                    e.Handled = true;
                    break;
                case Key.Escape:
                    KeyboardMenu.IsSubmenuOpen = false;
                    e.Handled = true;
                    break;
            }
        }

        private void LayoutItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListViewItem item && item.DataContext is KeyboardLayoutInfo layout)
            {
                e.Handled = true;
                SwitchTo(layout);
            }
        }

        /// <summary>Windows' older keyboard; LiberNT's own has the same name in the same folder.</summary>
        private static readonly string ScreenKeyboardPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "osk.exe");

        private void ScreenKeyboard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // through the shell: Windows starts a program that may type into every window (uiAccess) no other way
                Process.Start(new ProcessStartInfo(ScreenKeyboardPath) { UseShellExecute = true });
                KeyboardMenu.IsSubmenuOpen = false;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                ShellLogger.Warning($"Keyboard: the keyboard on the screen did not start: {ex.Message}");
                ShowStatus($"Could not open the keyboard: {ex.Message}");
            }
        }

        private async void SwitchTo(KeyboardLayoutInfo layout)
        {
            if (_switching) return;
            _switching = true;
            ShowStatus($"Switching to {layout.Name} ...");
            try
            {
                KeyboardLayoutService.SwitchResult r = await KeyboardLayoutService.SwitchToAsync(layout);
                UpdateCurrent(true);
                if (r.Ok)
                {
                    layoutText.Text = layout.ShortLabel; // the menu bar has focus now; show what was chosen
                    if (layout.HasNote || r.Message.Contains("wpeutil")) ShowStatus(r.Message + (layout.HasNote ? " " + layout.Note : ""));
                    else KeyboardMenu.IsSubmenuOpen = false;
                }
                else
                {
                    ShowStatus(r.Message);
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Keyboard: switch to {layout} failed: {ex.Message}");
                ShowStatus($"Could not switch: {ex.Message}");
            }
            finally
            {
                _switching = false;
            }
        }

        private void ShowStatus(string text)
        {
            statusText.Text = text;
            statusText.Visibility = Visibility.Visible;
        }

        /// <summary>Opens or closes the list (for a hotkey command later; the click is the main way).</summary>
        public void ToggleMenu()
        {
            KeyboardMenu.IsSubmenuOpen = !KeyboardMenu.IsSubmenuOpen;
        }
    }
}
