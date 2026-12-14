// Roda addition (13 Dec 2026, roadmap 3aq, 2979B 2980A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Settings group "Box colours": one choice from the fixed set (BoxColourSet) for each box of the Machines panel. Built
// here because the service and its store are this assembly's; the Settings window (Roda) only places the group.
// The Programs menu's boxes read one choice of the same setting (2979B). Desktop build only.
#if !RODAPE
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public static class BoxColoursPanel
    {
        private static readonly PanelBoxKind[] Boxes =
        {
            PanelBoxKind.VirtualMachines, PanelBoxKind.Containers, PanelBoxKind.Outgoing, PanelBoxKind.FileServers,
            PanelBoxKind.Tailscale, PanelBoxKind.Incoming, PanelBoxKind.Tools,
        };

        public static UIElement Create()
        {
            var store = MachinesMenu.Service.Store;
            var panel = new StackPanel { Margin = new Thickness(0, 10, 0, 6) };
            panel.Children.Add(new TextBlock { Text = L("Box colours"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            panel.Children.Add(new TextBlock
            {
                Text = L("The colour of each box in the Machines panel, and one colour each for the boxes of the Programs menu and of the Settings menu. The heading keeps the box's name in words, so colour is never the only sign."),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460, Opacity = 0.8, Margin = new Thickness(0, 0, 0, 6),
            });
            var boxes = Boxes.Select(k => (Key: k.ToString(), Label: MachinesPanelModel.HeadingOf(k)))
                .Append((BoxColourSet.ProgramsBox, L("Programs menu")))
                .Append((BoxColourSet.SettingsBox, L("Settings menu")));
            foreach (var (key, label) in boxes)
            {
                var box = key;
                var choice = new ComboBox { Width = 160, IsEditable = false };
                choice.Items.Add(L("Default"));
                foreach (var colour in BoxColourSet.All) choice.Items.Add(colour.Name);
                store.Data.BoxColours.TryGetValue(box, out string chosen);
                int at = BoxColourSet.All.ToList().FindIndex(c => c.Id == chosen);
                choice.SelectedIndex = at < 0 ? 0 : at + 1;
                choice.SelectionChanged += (s, e) => store.Update(d =>
                {
                    if (choice.SelectedIndex <= 0) d.BoxColours.Remove(box);
                    else d.BoxColours[box] = BoxColourSet.All[choice.SelectedIndex - 1].Id;
                }, false);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                row.Children.Add(new TextBlock { Text = label, Width = 200, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(choice);
                panel.Children.Add(row);
            }
            return panel;
        }
    }
}
#endif
