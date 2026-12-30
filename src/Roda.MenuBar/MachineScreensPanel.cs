// Roda addition (new file, 30 Dec 2026, 2354C). Licensed under the Apache License 2.0.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common.Localization;
using Roda.Machines;
using Roda.VirtualDesktops;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>The list under the screens in Settings: which screen the desktop of a Hyper-V or WSL machine always opens on. There
    /// only while the screens have desktops of their own, and with a machine to give one to.</summary>
    public sealed class MachineScreensPanel : StackPanel
    {
        private readonly MachinesService _service = MachinesMenu.Service;
        private string _drawn;

        public MachineScreensPanel()
        {
            Loaded += (s, e) =>
            {
                Read();
                _service.Updated += OnChanged;
                ScreenDesktops.Changed += OnChanged;
                _service.Refresh();   // WSL is read only when asked
            };
            Unloaded += (s, e) =>
            {
                _service.Updated -= OnChanged;
                ScreenDesktops.Changed -= OnChanged;
            };
        }

        private void OnChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(Read));

        private void Read()
        {
            IReadOnlyList<ScreenDesktopGroup> groups = ScreenDesktops.Current?.Groups(null) ?? Array.Empty<ScreenDesktopGroup>();
            // the numbers of the drawing above
            List<string> order = System.Windows.Forms.Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).Select(s => s.DeviceName).ToList();
            var screens = groups.Select(g => (g.Key, Number: order.IndexOf(g.Device) + 1, g.Main)).OrderBy(g => g.Number)
                .Select(g => (g.Key, g.Main ? L("Screen {0} (main)", g.Number) : L("Screen {0}", g.Number))).ToList();
            List<Machine> machines = _service.Current.VirtualMachines.Concat(_service.Current.Wsl).Where(m => !m.Hidden).ToList();
            string now = string.Join("|", screens.Concat(machines.Select(m => (m.Id, m.DisplayName))));
            if (now == _drawn) return;   // a reading comes every few seconds: an open list stays open
            _drawn = now;
            Fill(this, _service.Store, machines, screens);
        }

        internal static void Fill(StackPanel panel, MachinesStore store, IReadOnlyList<Machine> machines, IReadOnlyList<(string Key, string Text)> screens)
        {
            panel.Children.Clear();
            AutoTranslate.SetKeep(panel, true);   // Roda's words come through L; the rest are the machines' names
            if (screens.Count == 0 || machines.Count == 0) return;
            panel.Children.Add(new TextBlock { Text = L("Machines"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 10, 5, 2) });
            panel.Children.Add(new TextBlock
            {
                Text = L("A machine's desktop opens on the screen you open the machine from. One that is given a screen here always opens there."),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8, Margin = new Thickness(5, 0, 5, 6),
            });
            foreach (Machine m in machines)
            {
                store.Data.Screens.TryGetValue(m.Id, out string given);
                var choices = new List<(string Key, string Text)> { (null, L("Where I open it")) };
                choices.AddRange(screens);
                if (given != null && screens.All(s => s.Key != given)) choices.Add((given, L("A screen that is not connected")));
                var choice = new ComboBox { Width = 220, IsEditable = false };
                foreach (var c in choices) choice.Items.Add(c.Text);
                choice.SelectedIndex = choices.FindIndex(c => c.Key == given);
                choice.SelectionChanged += (s, e) => store.Update(d =>
                {
                    string key = choices[choice.SelectedIndex].Key;
                    if (key == null) d.Screens.Remove(m.Id);
                    else d.Screens[m.Id] = key;
                }, false);
                System.Windows.Automation.AutomationProperties.SetName(choice, L("The screen {0} opens on", m.DisplayName));
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 2, 0, 2) };
                row.Children.Add(new TextBlock { Text = m.DisplayName, Width = 200, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = m.DisplayName });
                row.Children.Add(choice);
                panel.Children.Add(row);
            }
        }
    }
}
#endif
