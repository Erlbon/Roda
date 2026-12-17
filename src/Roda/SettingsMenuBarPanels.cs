using Roda.Common;
using Roda.Common.Localization;
using Roda.MenuBar;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda
{
    // Roda addition (6 Dec 2026): the Menu Bar page's lists, built in code so the XAML keeps one host panel each.
    // 1900B/1901C pnlMenuBarItems, 1902B pnlRodaMenu, 1905C pnlScreens, 1906A pnlKeys, 1903A pnlClock (clock build).
    public partial class SettingsUI
    {
        private static readonly string[] KeyModifiers = { "Win", "Shift", "Alt", "Ctrl" };
        // handled in code with 3as (13 Dec 2026): Space too, the centre search's own key (Alt+Space), which the list lacked
        private static readonly string[] KeyLetters = Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).Append("Space").ToArray();
        private readonly List<(string Name, TextBlock Taken, Func<string[]> Get, Action<string[]> Set)> _takenMarks = new List<(string, TextBlock, Func<string[]>, Action<string[]>)>();

        private void loadMenuBarPanels()
        {
            buildMenuBarItems();
            buildRodaMenuList();
            buildScreens();
            buildKeys();
            buildClockGroup();
#if !RODAPE
            buildClipboardGroup();
#endif

            System.ComponentModel.PropertyChangedEventHandler changed = (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.MenuBarItemOrder) || MenuBarItemSwitches.Rebuilds(e.PropertyName))
                    Dispatcher.BeginInvoke(new Action(buildMenuBarItems));
                if (e.PropertyName == nameof(Settings.MenuBarScreenModes))
                    Dispatcher.BeginInvoke(new Action(buildScreens));
            };
            EventHandler taken = (s, e) => Dispatcher.BeginInvoke(new Action(showTakenKeys));
            _settings.PropertyChanged += changed;
            HotKeyStatus.Changed += taken;
            Closed += (s, e) => { _settings.PropertyChanged -= changed; HotKeyStatus.Changed -= taken; };
        }

        private static TextBlock RowLabel(string text, double width = 200) =>
            new TextBlock { Text = text, MinWidth = width, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 3, 10, 4) };

        private static Button SmallButton(string text, Action click, string name = null)
        {
            var b = new Button { Content = text, MinWidth = 26, Margin = new Thickness(2, 1, 2, 1), Padding = new Thickness(6, 0, 6, 0) };
            if (name != null)
            {
                b.ToolTip = name;
                System.Windows.Automation.AutomationProperties.SetName(b, name);
            }
            b.Click += (s, e) => click();
            return b;
        }

        #region Menu bar items (1900B, 1901C)

        private void buildMenuBarItems()
        {
            pnlMenuBarItems.Children.Clear();
            pnlMenuBarItems.Children.Add(new TextBlock
            {
                Text = "In the bar's order, left to right. Drag an item along the bar to move it there too; right-click an empty part of the bar for the same switches.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5, 0, 5, 4), Opacity = 0.75
            });
            // handled in code with 3as (13 Dec 2026): an item that cannot be on this PC is not listed (it was greyed)
            foreach (MenuBarItemSwitch sw in MenuBarItemSwitches.For(_settings).Where(sw => sw.Available))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                string id = sw.Id;
                row.Children.Add(SmallButton("↑", () => _settings.MenuBarItemOrder = MenuBarItemOrder.Move(_settings.MenuBarItemOrder, id, -1), string.Format(AutoTranslate.Text("Move {0} left"), sw.Label)));
                row.Children.Add(SmallButton("↓", () => _settings.MenuBarItemOrder = MenuBarItemOrder.Move(_settings.MenuBarItemOrder, id, 1), string.Format(AutoTranslate.Text("Move {0} right"), sw.Label)));
                row.Children.Add(RowLabel(sw.Label, 180));
                MenuBarItemSwitch captured = sw;
                if (sw.Kind == MenuBarItemSwitchKind.Place)
                {
                    var box = new ComboBox { Width = 160, IsEditable = false };
                    box.Items.Add(new ComboBoxItem { Content = "Menu bar" });
                    box.Items.Add(new ComboBoxItem { Content = "Status panel" });
                    box.SelectedIndex = sw.On ? 0 : 1;
                    box.SelectionChanged += (s, e) => captured.Set(box.SelectedIndex == 0);
                    row.Children.Add(box);
                }
                else
                {
                    var tick = new CheckBox { IsChecked = sw.On, VerticalAlignment = VerticalAlignment.Center, Content = new Label { Content = "On the bar" } };
                    tick.Click += (s, e) => captured.Set(tick.IsChecked == true);
                    row.Children.Add(tick);
                }
                pnlMenuBarItems.Children.Add(row);
            }
        }

        #endregion

        #region Roda menu (1902B)

        private ListBox _rodaMenuEntries;
        private TextBox _entryLabel, _entryTarget, _entryArguments;

        private void buildRodaMenuList()
        {
            pnlRodaMenu.Children.Clear();
            pnlRodaMenu.Children.Add(new TextBlock { Text = "Your own entries, at the top of the Roda menu:", Margin = new Thickness(5, 0, 5, 2) });

            var grid = new StackPanel { Orientation = Orientation.Horizontal };
            _rodaMenuEntries = new ListBox { Width = 300, Height = 110, Margin = new Thickness(5, 0, 5, 0) };
            grid.Children.Add(_rodaMenuEntries);
            var buttons = new StackPanel { Orientation = Orientation.Vertical };
            buttons.Children.Add(SmallButton("Add program...", addProgramEntry));
            buttons.Children.Add(SmallButton("Add folder...", addFolderEntry));
            buttons.Children.Add(SmallButton("Add command", () => addEntry(new RodaMenuEntry { Label = "New command", Target = "cmd.exe" })));
            buttons.Children.Add(SmallButton("Add separator", () => addEntry(new RodaMenuEntry { IsSeparator = true })));
            buttons.Children.Add(SmallButton("Remove", () => changeEntries((list, i) => { if (i >= 0) list.RemoveAt(i); return Math.Min(i, list.Count - 1); })));
            buttons.Children.Add(SmallButton("Up", () => changeEntries((list, i) => { if (i > 0) { var x = list[i]; list.RemoveAt(i); list.Insert(i - 1, x); return i - 1; } return i; })));
            buttons.Children.Add(SmallButton("Down", () => changeEntries((list, i) => { if (i >= 0 && i < list.Count - 1) { var x = list[i]; list.RemoveAt(i); list.Insert(i + 1, x); return i + 1; } return i; })));
            grid.Children.Add(buttons);
            pnlRodaMenu.Children.Add(grid);

            var edit = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            edit.Children.Add(RowLabel("Label", 40)); _entryLabel = new TextBox { Width = 110 }; edit.Children.Add(_entryLabel);
            edit.Children.Add(RowLabel("Target", 40)); _entryTarget = new TextBox { Width = 160 }; edit.Children.Add(_entryTarget);
            edit.Children.Add(RowLabel("Arguments", 60)); _entryArguments = new TextBox { Width = 110 }; edit.Children.Add(_entryArguments);
            edit.Children.Add(SmallButton("Save", saveSelectedEntry));
            pnlRodaMenu.Children.Add(edit);
            _rodaMenuEntries.SelectionChanged += (s, e) => showSelectedEntry();
            fillRodaMenuEntries(-1);

            pnlRodaMenu.Children.Add(new TextBlock { Text = "Roda's own entries:", Margin = new Thickness(5, 6, 5, 2) });
            var ticks = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 0) };
            // the extensions' own entries are hidden by their header (MenuBar skips a header in RodaMenuHidden); the
            // Settings page has no IRodaApplication, so the known ones are listed here
            string[] extensionEntries = { "Find files..." };
            foreach (string id in MenuBar.MenuBar.RodaMenuCommandIds.Where(x => !string.IsNullOrEmpty(x)).Concat(extensionEntries))
            {
                string name = extensionEntries.Contains(id) ? id : MenuBar.MenuBar.RodaMenuCommandName(id);
                var tick = new CheckBox { Content = new Label { Content = name }, MinWidth = 170, Margin = new Thickness(0, 1, 6, 1) };
                tick.IsChecked = !_settings.RodaMenuHidden.Contains(id);
                string captured = id;
                tick.Click += (s, e) =>
                {
                    var hidden = _settings.RodaMenuHidden.Where(h => h != captured).ToList();
                    if (tick.IsChecked != true) hidden.Add(captured);
                    _settings.RodaMenuHidden = hidden.ToArray();
                };
                ticks.Children.Add(tick);
            }
            pnlRodaMenu.Children.Add(ticks);
        }

        private void fillRodaMenuEntries(int select)
        {
            _rodaMenuEntries.Items.Clear();
            foreach (string line in _settings.RodaMenuEntries)
            {
                RodaMenuEntry e = RodaMenuEntry.Parse(line);
                _rodaMenuEntries.Items.Add(e.IsSeparator ? "— separator —" : e.Label + "   (" + e.Target + ")");
            }
            _rodaMenuEntries.SelectedIndex = select;
        }

        private void showSelectedEntry()
        {
            int i = _rodaMenuEntries.SelectedIndex;
            RodaMenuEntry e = i >= 0 && i < _settings.RodaMenuEntries.Length ? RodaMenuEntry.Parse(_settings.RodaMenuEntries[i]) : new RodaMenuEntry();
            _entryLabel.Text = e.Label; _entryTarget.Text = e.Target; _entryArguments.Text = e.Arguments;
        }

        private void saveSelectedEntry()
        {
            int i = _rodaMenuEntries.SelectedIndex;
            if (i < 0) return;
            changeEntries((list, at) =>
            {
                if (list[at] != "-")
                    list[at] = new RodaMenuEntry { Label = _entryLabel.Text.Replace("|", " "), Target = _entryTarget.Text.Replace("|", " "), Arguments = _entryArguments.Text }.ToString();
                return at;
            });
        }

        private void changeEntries(Func<List<string>, int, int> change)
        {
            var list = _settings.RodaMenuEntries.ToList();
            int select = change(list, _rodaMenuEntries.SelectedIndex);
            _settings.RodaMenuEntries = list.ToArray();
            fillRodaMenuEntries(select);
        }

        private void addEntry(RodaMenuEntry entry)
        {
            changeEntries((list, i) => { list.Add(entry.ToString()); return list.Count - 1; });
        }

        private void addProgramEntry()
        {
            using var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "Programs and shortcuts|*.exe;*.lnk;*.bat;*.cmd|All files|*.*" };
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                addEntry(new RodaMenuEntry { Label = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName), Target = dlg.FileName });
        }

        private void addFolderEntry()
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog();
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                addEntry(new RodaMenuEntry { Label = new System.IO.DirectoryInfo(dlg.SelectedPath).Name, Target = dlg.SelectedPath });
        }

        #endregion

        #region Screens (1905C)

        private void buildScreens()
        {
            pnlScreens.Children.Clear();
            var screens = System.Windows.Forms.Screen.AllScreens;
            pnlScreens.Children.Add(new TextBlock
            {
                Text = "Click a screen: full bar, short bar (the left side and the clock), or no bar. The main screen always has the full bar.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5, 0, 5, 4), Opacity = 0.75
            });

            int left = screens.Min(s => s.Bounds.Left), top = screens.Min(s => s.Bounds.Top);
            int right = screens.Max(s => s.Bounds.Right), bottom = screens.Max(s => s.Bounds.Bottom);
            double scale = Math.Min(420.0 / Math.Max(1, right - left), 150.0 / Math.Max(1, bottom - top));
            var canvas = new Canvas { Width = (right - left) * scale + 4, Height = (bottom - top) * scale + 4, Margin = new Thickness(5, 0, 5, 6), HorizontalAlignment = HorizontalAlignment.Left };

            int n = 0;
            foreach (var screen in screens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top))
            {
                n++;
                MenuBarScreenMode mode = MenuBarScreenModes.ModeFor(_settings.MenuBarScreenModes, screen.DeviceName, screen.Primary, _settings.EnableMenuBarMultiMon);
                double w = screen.Bounds.Width * scale - 4, h = screen.Bounds.Height * scale - 4;
                var face = new Grid { Width = w, Height = h };
                // an outline on the page's own background, so the theme's text stays readable (live check, 6 Dec 2026)
                var outline = new Rectangle { StrokeThickness = 1.5, Fill = Brushes.Transparent, RadiusX = 3, RadiusY = 3 };
                outline.SetResourceReference(Shape.StrokeProperty, "SettingsText");
                face.Children.Add(outline);
                // the bar itself: full width, half width (short) or none
                if (mode != MenuBarScreenMode.Off)
                    face.Children.Add(new Rectangle { Height = 6, Width = mode == MenuBarScreenMode.Full ? w - 4 : (w - 4) / 2, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2), Fill = SystemColors.HighlightBrush });
                face.Children.Add(new TextBlock
                {
                    Text = n + (screen.Primary ? " (main)" : "") + "\n" + (mode == MenuBarScreenMode.Full ? "Full bar" : mode == MenuBarScreenMode.Short ? "Short bar" : "No bar"),
                    TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                });
                if (!screen.Primary)
                {
                    face.Cursor = System.Windows.Input.Cursors.Hand;
                    string device = screen.DeviceName;
                    void next() => _settings.MenuBarScreenModes = MenuBarScreenModes.Set(_settings.MenuBarScreenModes, device, MenuBarScreenModes.Next(mode));
                    face.MouseLeftButtonUp += (s, e) => next();
                    IconFrame.MakeKeyboardButton(face, next, string.Format(AutoTranslate.Text("Screen {0}: change the menu bar"), n),
                        focused => outline.SetResourceReference(Shape.StrokeProperty, focused ? "RodaBarAmber" : "SettingsText"));
                    System.Windows.Automation.AutomationProperties.SetItemStatus(face, mode == MenuBarScreenMode.Full ? AutoTranslate.Text("Full bar") : mode == MenuBarScreenMode.Short ? AutoTranslate.Text("Short bar") : AutoTranslate.Text("No bar"));
                }
                Canvas.SetLeft(face, (screen.Bounds.Left - left) * scale + 2);
                Canvas.SetTop(face, (screen.Bounds.Top - top) * scale + 2);
                canvas.Children.Add(face);
            }
            pnlScreens.Children.Add(canvas);
        }

        #endregion

        #region Keys (1906A)

        private void buildKeys()
        {
            pnlKeys.Children.Clear();
            _takenMarks.Clear();
            _takenMarks.Add((HotKeyStatus.RodaMenu, txtRodaMenuHotKeyTaken, () => _settings.MenuHotKey, v => _settings.MenuHotKey = v));
            addKeyRow("Calendar", HotKeyStatus.Calendar, () => _settings.EnableCalendarHotKey, v => _settings.EnableCalendarHotKey = v, () => _settings.CalendarHotKey, v => _settings.CalendarHotKey = v);
            addKeyRow("Search box", HotKeyStatus.Search, () => _settings.EnableSearchHotKey, v => _settings.EnableSearchHotKey = v, () => _settings.SearchHotKey, v => _settings.SearchHotKey = v);
            // Roda addition (11 Dec 2026, 1629B): Alt+Space
            addKeyRow("Search in the centre", HotKeyStatus.CentreSearch, () => _settings.EnableCentreSearchHotKey, v => _settings.EnableCentreSearchHotKey = v, () => _settings.CentreSearchHotKey, v => _settings.CentreSearchHotKey = v);
#if !RODAPE
            addKeyRow("Status panel", HotKeyStatus.ActionCentre, () => _settings.EnableActionCentreHotKey, v => _settings.EnableActionCentreHotKey = v, () => _settings.ActionCentreHotKey, v => _settings.ActionCentreHotKey = v);
            // Roda addition (13 Dec 2026, 1643A, 2921A): clipboard history shortcut (Win+V by default)
            addKeyRow("Clipboard history", HotKeyStatus.Clipboard, () => _settings.EnableClipboardHotKey, v => _settings.EnableClipboardHotKey = v, () => _settings.ClipboardHotKey, v => _settings.ClipboardHotKey = v);
            // Roda addition (7 Dec 2026, 2040A): the Settings menu's key, off by default
            addKeyRow("Settings menu", HotKeyStatus.SettingsMenu, () => _settings.EnableSettingsMenuHotKey, v => _settings.EnableSettingsMenuHotKey = v, () => _settings.SettingsMenuHotKey, v => _settings.SettingsMenuHotKey = v);
            // Roda addition (7 Dec 2026, 2198B): the desktop keys; only the move pair starts on
            addKeyRow("Desktop list", HotKeyStatus.DesktopList, () => _settings.EnableDesktopListHotKey, v => _settings.EnableDesktopListHotKey = v, () => _settings.DesktopListHotKey, v => _settings.DesktopListHotKey = v);
            addModifierRow("Go to desktop", "1 to 9", HotKeyStatus.GoToDesktop, () => _settings.EnableGoToDesktopHotKeys, v => _settings.EnableGoToDesktopHotKeys = v, () => _settings.GoToDesktopHotKeyModifiers, v => _settings.GoToDesktopHotKeyModifiers = v);
            addModifierRow("Move window to desktop", "Left / Right", HotKeyStatus.MoveWindowDesktop, () => _settings.EnableMoveWindowDesktopHotKeys, v => _settings.EnableMoveWindowDesktopHotKeys = v, () => _settings.MoveWindowDesktopHotKeyModifiers, v => _settings.MoveWindowDesktopHotKeyModifiers = v);
            showDesktopReach();
            addFixedKeyRow("Send to AI", "Shift+Print Screen", "Crops an area of the screen and sends it to the AI window you used last.",
                           HotKeyStatus.SendToAi, () => _settings.EnableSendToAiHotKey, v => _settings.EnableSendToAiHotKey = v);
#endif
            showTakenKeys();
        }

#if !RODAPE
        // 2196A: say what works with this Windows' desktops
        private void showDesktopReach()
        {
            var service = Roda.VirtualDesktops.DesktopService.Instance;
            txtDesktopReach.Text = service == null ? "" : service.ReachText;
        }

        /// <summary>A key row whose key is fixed (the digits, the arrows): up to three modifiers to pick.</summary>
        private void addModifierRow(string label, string keysText, string statusName, Func<bool> getOn, Action<bool> setOn, Func<string[]> getMods, Action<string[]> setMods)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var tick = new CheckBox { IsChecked = getOn(), Content = new Label { Content = label }, MinWidth = 160, VerticalAlignment = VerticalAlignment.Center };
            tick.Click += (s, e) => setOn(tick.IsChecked == true);
            row.Children.Add(tick);

            string[] mods = getMods() ?? new string[0];
            var boxes = new List<ComboBox>();
            for (int i = 0; i < 3; i++)
            {
                var box = new ComboBox { Width = 55, Margin = new Thickness(5, -1, 0, 0), IsEditable = false };
                if (i > 0) box.Items.Add("None");
                foreach (string m in KeyModifiers) box.Items.Add(m);
                box.SelectedItem = mods.Length > i ? mods[i] : (i > 0 ? "None" : null);
                box.IsEnabled = tick.IsChecked == true;
                tick.Click += (s, e) => box.IsEnabled = tick.IsChecked == true;
                boxes.Add(box);
                row.Children.Add(box);
            }
            SelectionChangedEventHandler save = (s, e) =>
            {
                var picked = boxes.Select(b => b.SelectedItem as string).Where(m => !string.IsNullOrEmpty(m) && m != "None").Distinct().ToArray();
                if (picked.Length > 0) setMods(picked);
            };
            foreach (ComboBox b in boxes) b.SelectionChanged += save;
            row.Children.Add(new TextBlock { Text = "+ " + keysText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });

            var taken = new TextBlock { Text = "taken", Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            row.Children.Add(taken);
            _takenMarks.Add((statusName, taken, null, null));
            pnlKeys.Children.Add(row);
        }
#endif

        private void addKeyRow(string label, string statusName, Func<bool> getOn, Action<bool> setOn, Func<string[]> getKeys, Action<string[]> setKeys)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var tick = new CheckBox { IsChecked = getOn(), Content = new Label { Content = label }, MinWidth = 160, VerticalAlignment = VerticalAlignment.Center };
            tick.Click += (s, e) => setOn(tick.IsChecked == true);
            row.Children.Add(tick);

            string[] keys = getKeys() ?? new string[0];
            ComboBox Combo(IEnumerable<string> items, int index, double width)
            {
                var box = new ComboBox { Width = width, Margin = new Thickness(5, -1, 0, 0), IsEditable = false };
                foreach (string item in items) box.Items.Add(item);
                box.SelectedItem = keys.Length > index ? keys[index] : null;
                box.IsEnabled = tick.IsChecked == true;
                tick.Click += (s, e) => box.IsEnabled = tick.IsChecked == true;
                row.Children.Add(box);
                return box;
            }
            ComboBox mod1 = Combo(KeyModifiers, 0, 55);
            ComboBox mod2 = Combo(new[] { "None" }.Concat(KeyModifiers), 1, 55);
            ComboBox key = Combo(KeyLetters, 2, 62);   // wide enough for "Space"
            SelectionChangedEventHandler save = (s, e) =>
            {
                if (mod1.SelectedItem == null || mod2.SelectedItem == null || key.SelectedItem == null) return;
                setKeys(new[] { (string)mod1.SelectedItem, (string)mod2.SelectedItem, (string)key.SelectedItem });
            };
            mod1.SelectionChanged += save; mod2.SelectionChanged += save; key.SelectionChanged += save;

            var taken = new TextBlock { Text = "taken", Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            row.Children.Add(taken);
            _takenMarks.Add((statusName, taken, getKeys, setKeys));
            pnlKeys.Children.Add(row);
        }

        // Roda addition (7 Dec 2026, 2135A): a key that cannot be changed, only switched on and off
        private void addFixedKeyRow(string label, string keys, string tip, string statusName, Func<bool> getOn, Action<bool> setOn)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, ToolTip = tip };
            var tick = new CheckBox { IsChecked = getOn(), Content = new Label { Content = label }, MinWidth = 160, VerticalAlignment = VerticalAlignment.Center };
            tick.Click += (s, e) => setOn(tick.IsChecked == true);
            row.Children.Add(tick);
            row.Children.Add(new TextBlock { Text = keys, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            var taken = new TextBlock { Text = "taken", Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            row.Children.Add(taken);
            _takenMarks.Add((statusName, taken, null, null));
            pnlKeys.Children.Add(row);
        }

        private void showTakenKeys()
        {
            foreach (var (name, mark, get, set) in _takenMarks)
            {
                bool taken = HotKeyStatus.IsTaken(name);
                mark.Visibility = taken ? Visibility.Visible : Visibility.Collapsed;
                mark.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
                mark.Inlines.Clear();
                mark.Inlines.Add(new Run("taken"));
                mark.ToolTip = "Windows or another program already uses this key.";
                // handled in code with 3as (13 Dec 2026): Roda finds the nearest free key and offers it as one click
                string[] free = taken && get != null ? HotKeyManager.NearestFree(get()) : null;
                if (free == null) continue;
                var use = new Hyperlink(new Run(string.Format(AutoTranslate.Text("use {0}"), string.Join("+", free.Where(k => k != "None")))));
                use.Click += (s, e) => { set(free); buildKeys(); };
                mark.Inlines.Add(new Run(" · "));
                mark.Inlines.Add(use);
            }
        }

        #endregion
    }
}
