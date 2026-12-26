// Roda addition (18 Dec 2026, 3832B+C). Licensed under the Apache License 2.0.
// The power plan editor, opened by "Edit plans…" in the plan item's flyout, in the dialog colours (RodaDialogWindow).
// Left: the plans, and at the foot of the list a switch between two views of the chosen plan: Simple (3832B, the three idle
// timers as stepped bars: turn off the screen, sleep, hibernate) and All settings (3832C, every setting Windows has, with a
// search, the filters Visible / All / Hidden / Modified, groups that fold, plugged in and on battery, and a reset). A PC
// without a battery shows plugged in only. Duplicate and Delete are not in it (3832, the owner: the switch takes their place).

using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    public sealed class PowerPlanEditor : Window
    {
        private static PowerPlanEditor _open;

        /// <summary>Opens the editor, or brings the open one forward.</summary>
        public static void ShowWindow()
        {
            if (_open == null)
            {
                _open = new PowerPlanEditor();
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private readonly bool _battery = BatteryItem.HasBattery();
        private readonly StackPanel _plansList = new StackPanel();
        private readonly TextBlock _title = new TextBlock { FontSize = RodaFonts.MediumTitleSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _inUse = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
        private readonly Button _activate = new Button { Padding = new Thickness(14, 3, 14, 3), VerticalAlignment = VerticalAlignment.Center };
        private readonly ContentControl _view = new ContentControl { Margin = new Thickness(0, 10, 0, 0) };
        private readonly CheckBox _all = new CheckBox { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _simpleLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _allLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private StackPanel _table = new StackPanel();
        private readonly System.Threading.SemaphoreSlim _writing = new System.Threading.SemaphoreSlim(1, 1);
        private readonly HashSet<string> _unfolded = new HashSet<string>();
        private readonly string _idleName = AutoTranslate.Text("When the PC is idle");

        private List<PowerPlan> _plans = new List<PowerPlan>();
        private Guid _active;
        private Guid _selected;
        private Guid _settingsPlan;   // the plan _settings belong to: writes go there, whatever is selected by now
        private List<PowerSetting> _settings = new List<PowerSetting>();
        private PowerSettingFilter _filter = PowerSettingFilter.Visible;
        private string _search = "";

        private PowerPlanEditor()
        {
            Title = "Power plans";
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml") });
            Width = 920;
            Height = 660;
            MinWidth = 680;
            MinHeight = 440;
            this.KeepInWorkArea();
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            _unfolded.Add(_idleName);

            _all.SetResourceReference(StyleProperty, "RodaSwitch");
            _all.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
            _simpleLabel.Text = AutoTranslate.Text("Simple");
            _allLabel.Text = AutoTranslate.Text("All settings");
            System.Windows.Automation.AutomationProperties.SetName(_all, _allLabel.Text);
            _all.Checked += (s, e) => ShowView();
            _all.Unchecked += (s, e) => ShowView();
            _activate.Content = AutoTranslate.Text("Activate");
            _activate.Click += async (s, e) =>
            {
                await Task.Run(() => PowerPlans.SetActive(_selected));
                await RefreshPlansAsync();
            };

            var toggle = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 12) };
            toggle.Children.Add(_simpleLabel);
            toggle.Children.Add(_all);
            toggle.Children.Add(_allLabel);
            var heading = new TextBlock { Text = AutoTranslate.Text("Power plans"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(14, 14, 14, 8) };
            var credit = new CreditLine { Credit = "PowerPlanHub", Margin = new Thickness(14, 0, 14, 12) };
            var left = new DockPanel { Width = 230 };
            DockPanel.SetDock(toggle, Dock.Bottom);
            DockPanel.SetDock(heading, Dock.Top);
            DockPanel.SetDock(credit, Dock.Bottom);
            left.Children.Add(credit);
            left.Children.Add(toggle);
            left.Children.Add(heading);
            left.Children.Add(new ScrollViewer { Content = _plansList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var divider = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = left };
            divider.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            DockPanel.SetDock(_activate, Dock.Right);
            header.Children.Add(_activate);
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            name.Children.Add(_title);
            name.Children.Add(_inUse);
            header.Children.Add(name);
            var right = new DockPanel { Margin = new Thickness(18, 14, 18, 14) };
            DockPanel.SetDock(header, Dock.Top);
            right.Children.Add(header);
            right.Children.Add(_view);

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(right, 1);
            root.Children.Add(divider);
            root.Children.Add(right);
            Content = root;

            PowerPlans.Changed += OnPlanChanged;
            Closed += (s, e) => PowerPlans.Changed -= OnPlanChanged;
            Loaded += async (s, e) => await RefreshPlansAsync();
        }

        private void OnPlanChanged() => Dispatcher.InvokeAsync(RefreshPlansAsync);

        // ---------- the plans ----------

        private async Task RefreshPlansAsync()
        {
            List<PowerPlan> plans = await Task.Run(PowerPlans.Read);
            _active = await Task.Run(() => PowerPlans.Active()) ?? Guid.Empty;
            if (plans.Count == 0) return;
            _plans = plans;
            Guid before = _selected;
            if (!_plans.Any(p => p.Id == _selected)) _selected = _plans.Any(p => p.Id == _active) ? _active : _plans[0].Id;
            IconFrame.KeepKeyboard(_plansList, ShowPlans);
            if (_selected != before) await LoadSettingsAsync();
        }

        private void ShowPlans()
        {
            _plansList.Children.Clear();
            foreach (PowerPlan plan in _plans)
            {
                PowerPlan p = plan;
                bool chosen = p.Id == _selected;
                var name = new TextBlock { Text = p.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                var inUse = new TextBlock { Text = p.Id == _active ? AutoTranslate.Text("In use") : "", FontSize = RodaFonts.SmallSize, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center };
                var row = new DockPanel { Margin = new Thickness(13, 5, 13, 5), Background = Brushes.Transparent };
                DockPanel.SetDock(inUse, Dock.Right);
                row.Children.Add(inUse);
                if (chosen)   // 4334A: the mark of a chosen line, at the frame's left edge
                {
                    var mark = new Border { Width = 3, Margin = new Thickness(-13, -5, 10, -5) };
                    mark.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
                    DockPanel.SetDock(mark, Dock.Left);
                    row.Children.Add(mark);
                }
                row.Children.Add(name);
                var frame = new DecoBorder { Child = row, Cursor = Cursors.Hand, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1) };
                frame.SetResourceReference(Border.BackgroundProperty, chosen ? "RodaListChosen" : "SettingsContentBackground");
                frame.MouseLeftButtonUp += async (s, e) => await Choose(p.Id);
                IconFrame.MakeKeyboardButton(frame, async () => await Choose(p.Id), p.Name);
                System.Windows.Automation.AutomationProperties.SetItemStatus(frame, string.Join(", ", new[] { chosen ? AutoTranslate.Text("Selected") : "", inUse.Text }.Where(s => s.Length > 0)));
                _plansList.Children.Add(frame);
            }
            PowerPlan shown = _plans.First(p => p.Id == _selected);
            _title.Text = shown.Name;
            _inUse.Text = shown.Id == _active ? AutoTranslate.Text("In use") : "";
            _activate.Visibility = shown.Id == _active ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task Choose(Guid plan)
        {
            if (plan == _selected) return;
            _selected = plan;
            IconFrame.KeepKeyboard(_plansList, ShowPlans);
            await LoadSettingsAsync();
        }

        private async Task LoadSettingsAsync()
        {
            Guid plan = _selected;
            if (plan == Guid.Empty) return;
            List<PowerSetting> settings = await Task.Run(() => PowerSettings.Load(plan));
            if (plan != _selected) return;
            _settings = settings;
            _settingsPlan = plan;
            ShowView();
        }

        /// <summary>Writes a value; true when Windows took it. The setting keeps what Windows has, so a refusal leaves the old value.</summary>
        private async Task<bool> Set(PowerSetting setting, bool pluggedIn, uint value)
        {
            Guid plan = _settingsPlan;
            await _writing.WaitAsync();   // one write at a time, in the order they were made
            try
            {
                bool ok = await Task.Run(() => PowerSettings.Write(plan, setting, pluggedIn, value));
                if (ok)
                {
                    if (pluggedIn) setting.Ac = value; else setting.Dc = value;
                }
                return ok;
            }
            finally { _writing.Release(); }
        }

        // ---------- the two views ----------

        private void ShowView()
        {
            bool all = _all.IsChecked == true;
            _simpleLabel.FontWeight = all ? FontWeights.Normal : FontWeights.SemiBold;
            _allLabel.FontWeight = all ? FontWeights.SemiBold : FontWeights.Normal;
            _simpleLabel.Opacity = all ? 0.6 : 1;
            _allLabel.Opacity = all ? 1 : 0.6;
            _view.Content = all ? AllView() : SimpleView();
        }

        private static TextBlock Section(string text) => new TextBlock { Text = AutoTranslate.Text(text), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 8) };

        private static string TimerText(uint seconds)
        {
            (string format, uint number) = PowerSettingLogic.TimerLabel(seconds);
            return string.Format(AutoTranslate.Text(format), number);
        }

        private UIElement SimpleView()
        {
            var panel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            panel.Children.Add(Section("When the PC is idle"));
            foreach ((Guid group, Guid id) in PowerSettingLogic.IdleTimers)
            {
                PowerSetting timer = _settings.FirstOrDefault(s => s.Group == group && s.Id == id);
                if (timer == null) continue;
                panel.Children.Add(new TextBlock { Text = timer.Name, Margin = new Thickness(0, 6, 0, 6) });
                if (timer.Ac.HasValue) panel.Children.Add(Strip(timer, true));
                if (_battery && timer.Dc.HasValue) panel.Children.Add(Strip(timer, false));
            }
            if (!_battery)
                panel.Children.Add(new TextBlock { Text = AutoTranslate.Text("Plugged in only: this PC has no battery. Switch to All settings for the rest, brightness included."), TextWrapping = TextWrapping.Wrap, Opacity = 0.7, Margin = new Thickness(0, 4, 0, 0) });
            return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        private UIElement Strip(PowerSetting timer, bool pluggedIn)
        {
            uint current = (pluggedIn ? timer.Ac : timer.Dc).Value;
            List<uint> steps = PowerSettingLogic.TimerSteps(current);
            List<string> labels = steps.Select(TimerText).ToList();
            int at = steps.IndexOf(current);
            var strip = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            if (_battery) strip.Children.Add(new TextBlock { Text = AutoTranslate.Text(pluggedIn ? "Plugged in" : "On battery"), FontSize = RodaFonts.NoteSize, Opacity = 0.7, Margin = new Thickness(0, 0, 0, 4) });
            strip.Children.Add(StepBars.Build(labels, labels, at + 1, at, 10, 4, async i =>
            {
                if (await Set(timer, pluggedIn, steps[i]) && _all.IsChecked != true) IconFrame.KeepKeyboard(_view, () => _view.Content = SimpleView());
            }, "SettingsText", "SettingsText", "SettingsTextBoxBackground", "SettingsButtonBorder"));
            return strip;
        }

        private UIElement AllView()
        {
            var search = new TextBox { Width = 220, Text = _search, Margin = new Thickness(0, 0, 14, 0), ToolTip = AutoTranslate.Text("Search settings") };
            System.Windows.Automation.AutomationProperties.SetName(search, AutoTranslate.Text("Search settings"));
            search.TextChanged += (s, e) => { _search = search.Text; ShowTable(); };
            _table = new StackPanel();
            var scroll = new ScrollViewer { Content = _table, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var chips = new StackPanel { Orientation = Orientation.Horizontal };
            void ShowChosen()
            {
                foreach (DecoBorder chip in chips.Children)
                {
                    bool chosen = (PowerSettingFilter)chip.Tag == _filter;
                    chip.SetResourceReference(Border.BackgroundProperty, chosen ? "SettingsButtonPressedBackground" : "SettingsContentBackground");
                    System.Windows.Automation.AutomationProperties.SetItemStatus(chip, chosen ? AutoTranslate.Text("Selected") : "");
                }
            }
            foreach ((PowerSettingFilter filter, string text) in new[] { (PowerSettingFilter.Visible, "Visible"), (PowerSettingFilter.All, "All"), (PowerSettingFilter.Hidden, "Hidden"), (PowerSettingFilter.Modified, "Modified") })
            {
                PowerSettingFilter f = filter;
                void Filter()
                {
                    _filter = f;
                    ShowChosen();
                    ShowTable();
                    scroll.ScrollToTop();
                }
                var chip = new DecoBorder { Tag = f, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 4, 0), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Child = new TextBlock { Text = AutoTranslate.Text(text) } };
                chip.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");
                chip.MouseLeftButtonUp += (s, e) => Filter();
                IconFrame.MakeKeyboardButton(chip, Filter, AutoTranslate.Text(text));
                chips.Children.Add(chip);
            }
            ShowChosen();
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            bar.Children.Add(search);
            bar.Children.Add(chips);

            var heads = Columns();
            heads.Children.Add(Head("Setting", 0));
            heads.Children.Add(Head("Plugged in", 1));
            if (_battery) heads.Children.Add(Head("On battery", 2));

            var all = new DockPanel();
            DockPanel.SetDock(bar, Dock.Top);
            DockPanel.SetDock(heads, Dock.Top);
            all.Children.Add(bar);
            all.Children.Add(heads);
            all.Children.Add(scroll);
            ShowTable();
            return all;
        }

        private Grid Columns()
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 180 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(_battery ? 170 : 0) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            return grid;
        }

        private static TextBlock Head(string text, int column)
        {
            var head = new TextBlock { Text = AutoTranslate.Text(text), FontSize = RodaFonts.NoteSize, Opacity = 0.7 };
            Grid.SetColumn(head, column);
            return head;
        }

        private void ShowTable()
        {
            _table.Children.Clear();
            bool openAll = !string.IsNullOrWhiteSpace(_search) || _filter == PowerSettingFilter.Modified || _filter == PowerSettingFilter.Hidden;
            var groups = PowerSettingLogic.Grouped(_settings.Where(s => PowerSettingLogic.Show(s, _filter, _search, _battery)), _idleName);
            if (groups.Count == 0) _table.Children.Add(new TextBlock { Text = AutoTranslate.Text("Nothing matches."), Opacity = 0.7, Margin = new Thickness(0, 12, 0, 0) });
            foreach ((string name, List<PowerSetting> settings) in groups)
            {
                bool open = openAll || _unfolded.Contains(name);
                string groupName = name;
                var text = new TextBlock { Text = (open ? "▾ " : "▸ ") + name + $"  ({settings.Count})", FontWeight = FontWeights.SemiBold };
                var head = new DecoBorder { Child = text, BorderThickness = new Thickness(1), Margin = new Thickness(0, 9, 0, 3), Background = Brushes.Transparent };
                if (!openAll)   // what a search or a filter finds always shows
                {
                    void Fold()
                    {
                        if (!head.IsKeyboardFocused) Keyboard.ClearFocus();   // a number typed in a row is committed before the table is rebuilt
                        if (!_unfolded.Remove(groupName)) _unfolded.Add(groupName);
                        IconFrame.KeepKeyboard(_table, ShowTable);
                    }
                    head.Cursor = Cursors.Hand;
                    head.MouseLeftButtonUp += (s, e) => Fold();
                    IconFrame.MakeKeyboardButton(head, Fold, name);
                    AccessibleNames.Say(head, $"{name} ({settings.Count})");
                    System.Windows.Automation.AutomationProperties.SetItemStatus(head, AutoTranslate.Text(open ? "Unfolded" : "Folded"));
                }
                _table.Children.Add(head);
                if (open) foreach (PowerSetting setting in settings) _table.Children.Add(Row(setting));
            }
        }

        private UIElement Row(PowerSetting setting)
        {
            var grid = Columns();
            grid.Margin = new Thickness(0, 3, 0, 3);
            var name = new TextBlock { Text = setting.Name, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var reset = new Button { Content = "↺", MinWidth = 28, ToolTip = AutoTranslate.Text("Back to Windows' own value"), IsEnabled = PowerSettingLogic.IsModified(setting, _battery), HorizontalAlignment = HorizontalAlignment.Left };
            AccessibleNames.Say(reset, AutoTranslate.Text("Back to Windows' own value") + ", " + AutoTranslate.Text(setting.Name));
            Action changed = () => reset.IsEnabled = PowerSettingLogic.IsModified(setting, _battery);
            reset.Click += async (s, e) =>
            {
                if (setting.Ac.HasValue && setting.DefaultAc.HasValue && setting.Ac != setting.DefaultAc) await Set(setting, true, setting.DefaultAc.Value);
                if (_battery && setting.Dc.HasValue && setting.DefaultDc.HasValue && setting.Dc != setting.DefaultDc) await Set(setting, false, setting.DefaultDc.Value);
                IconFrame.KeepKeyboard(_table, ShowTable);
            };
            Grid.SetColumn(reset, 3);
            grid.Children.Add(name);
            grid.Children.Add(Editor(setting, true, 1, changed));
            if (_battery) grid.Children.Add(Editor(setting, false, 2, changed));
            grid.Children.Add(reset);
            return grid;
        }

        private UIElement Editor(PowerSetting setting, bool pluggedIn, int column, Action changed)
        {
            uint? Value() => pluggedIn ? setting.Ac : setting.Dc;
            string name = AutoTranslate.Text(setting.Name) + ", " + AutoTranslate.Text(pluggedIn ? "Plugged in" : "On battery");
            FrameworkElement editor;
            if (!Value().HasValue)
                editor = new TextBlock { Text = "–", Opacity = 0.5, VerticalAlignment = VerticalAlignment.Center };
            else if (setting.Options.Count > 0)
            {
                var box = new ComboBox { Width = 156, ItemsSource = setting.Options.Select(o => o.Value).ToList(), SelectedIndex = setting.Options.FindIndex(o => o.Key == Value()) };
                AccessibleNames.Say(box, name);
                bool restoring = false;
                box.SelectionChanged += async (s, e) =>
                {
                    if (restoring || box.SelectedIndex < 0) return;
                    if (!await Set(setting, pluggedIn, setting.Options[box.SelectedIndex].Key))
                    {
                        restoring = true;
                        box.SelectedIndex = setting.Options.FindIndex(o => o.Key == Value());
                        restoring = false;
                    }
                    changed();
                };
                editor = box;
            }
            else
            {
                var text = new TextBox { Text = Value().ToString(), Width = 76, HorizontalContentAlignment = HorizontalAlignment.Right };
                AccessibleNames.Say(text, string.IsNullOrEmpty(setting.Units) ? name : name + ", " + AutoTranslate.Text(setting.Units));
                async Task Commit()
                {
                    if (uint.TryParse(text.Text.Trim(), out uint typed))
                    {
                        uint snapped = PowerSettingLogic.Snap(setting, typed);
                        if (snapped != Value()) await Set(setting, pluggedIn, snapped);
                    }
                    text.Text = Value().ToString();
                    changed();
                }
                text.KeyDown += async (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; await Commit(); } };
                text.LostFocus += async (s, e) => await Commit();
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                line.Children.Add(text);
                line.Children.Add(new TextBlock { Text = setting.Units, Opacity = 0.7, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 80 });
                editor = line;
            }
            editor.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(editor, column);
            return editor;
        }
    }
}
