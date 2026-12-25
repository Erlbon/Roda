// Roda addition (25 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    /// <summary>The bar's stick button: there while a stick, or a USB hard disk Windows can let go of, is in.</summary>
    internal sealed class StickButton
    {
        private readonly DriveList _list;
        private readonly Action<string> _open;
        private bool _wanted;

        public MenuItem Root { get; } = new MenuItem { Name = "StickMenu", Visibility = Visibility.Collapsed };

        public StickButton(DriveList list, Action<string> open)
        {
            _list = list;
            _open = open;
            FlatMenuButton.Apply(Root);
            _list.Changed += Show;
        }

        /// <summary>False on a bar that has no room for it.</summary>
        public bool Wanted
        {
            set
            {
                _wanted = value;
                Show();
            }
        }

        public void Detach() => _list.Changed -= Show;

        private void Show()
        {
            DriveLine[] sticks = _list.Drives.Where(d => d.IsStick).ToArray();
            Root.Items.Clear();
            foreach (IGrouping<string, DriveLine> stick in sticks.GroupBy(d => d.Device))   // a stick with two partitions is taken out once
            {
                if (Root.Items.Count > 0) Root.Items.Add(new Separator());
                foreach (DriveLine drive in stick)
                {
                    string name = sticks.Length > 1 ? $"{drive.Name} {drive.Letter}" : drive.Name;
                    Root.Items.Add(Line(string.Format(AutoTranslate.Text("Open {0}"), name), null, () => _open(drive.Root)));
                }
                DriveLine first = stick.First();
                Root.Items.Add(Line(AutoTranslate.Text("Take it out"), string.Format(AutoTranslate.Text("Take out {0}"), first.Name), () => Run(first)));
            }
            Root.Visibility = _wanted && sticks.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static MenuItem Line(string text, string spoken, Action click)
        {
            var says = new TextBlock { Text = text };
            AutoTranslate.SetKeep(says, true);
            var line = new MenuItem { Header = says };
            AutomationProperties.SetName(line, spoken ?? text);
            line.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemContainerStyle");
            line.Click += (s, e) => click();
            return line;
        }

        /// <summary>Takes it out and says when it can be pulled: in the status panel, or in a box when the panel is off.</summary>
        internal static async void Run(DriveLine drive)
        {
            if (!await TakeOut.Run(drive)) return;
            string title = string.Format(AutoTranslate.Text("\"{0}\" can be taken out now"), drive.Name);
            string message = AutoTranslate.Text("Windows has let go of it.");
            if (ActionCentreHost.Instance is ActionCentreHost host)
                host.Center.Post(new Alert { Key = "drive-out", Source = AutoTranslate.Text("Drives"), Title = title, Message = message, Colour = AlertColour.Green, ExpiresAt = DateTime.Now.AddMinutes(1) });
            else
                RodaMessage.Show(message, title, RodaMessageImage.Information);
        }
    }
}
