// Roda addition (7 Dec 2026, cards 1824B, 1845B, 2195A, 2200A, 2201A). Licensed under the Apache License 2.0, like
// the rest of this tree. The app bar and Windows' virtual desktops: only this desktop's programs unless "Show all
// desktops" is on, the desktop icon beside each running program (the current one filled), the "all" mark for a
// program on every desktop, and the right-click lines "Move to desktop" and "Show ... on every desktop".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;
using Roda.VirtualDesktops;

namespace Roda.ActionCentre
{
    public partial class AppBarPanel
    {
        /// <summary>"Show all desktops" was switched (the host reads the list again).</summary>
        public event EventHandler AllDesktopsChanged;

        private static DesktopService Desktops => DesktopService.Instance;

        private bool ManyDesktops => Desktops != null && Desktops.Desktops.Count > 1;

        private void UpdateDesktopsRow()
        {
            // 2662A: the row belongs to the Programs room
            DesktopsRow.Visibility = ManyDesktops && _room == PanelRooms.Programs ? Visibility.Visible : Visibility.Collapsed;
            AllDesktopsText.Text = _options.AllDesktops ? "Show this desktop only" : "Show all desktops";
            string here = Desktops?.Current?.DisplayName ?? "this desktop";
            AllDesktopsButton.ToolTip = _options.AllDesktops
                ? "Programs on every desktop are listed now"
                : $"Only the programs on {here} are listed now";
        }

        private void AllDesktops_Click(object sender, RoutedEventArgs e)
        {
            _options.AllDesktops = !_options.AllDesktops;
            _signature = null;
            UpdateDesktopsRow();
            AllDesktopsChanged?.Invoke(this, EventArgs.Empty);
        }

        private string DesktopSignature()
        {
            var d = Desktops;
            if (d == null) return "";
            var sb = new StringBuilder("|d");
            foreach (DesktopInfo x in d.Desktops) sb.Append(x.Id.ToString("N").Substring(0, 6)).Append(x.IsCurrent ? "*" : "").Append(',');
            return sb.Append(_options.AllDesktops).ToString();
        }

        /// <summary>The icons of the desktops a running program's windows are on (1824B), up to three, or "all".</summary>
        private void AddDesktopMarks(Panel end, ProgramLine line)
        {
            var service = Desktops;
            if (service == null || !ManyDesktops) return;
            if (line.Windows.Count > 0 && line.Windows.All(w => w.OnEveryDesktop))
            {
                var all = DesktopIcon.MakeEvery("RodaBarText", 18);
                all.Margin = new Thickness(6, 0, 0, 0);
                all.ToolTip = "On every desktop";
                end.Children.Add(all);
                return;
            }
            List<Guid> order = service.Desktops.Select(d => d.Id).ToList();
            foreach (Guid id in AppBarLines.DesktopsOf(line, order).Take(3))
            {
                DesktopInfo d = service.Desktops.FirstOrDefault(x => x.Id == id);
                if (d == null) continue;
                FrameworkElement icon = DesktopIcon.Make(d.Number, d.IsCurrent, "RodaBarText", "RodaSurfaceBack", 20);
                var holder = new Border { Child = icon, Margin = new Thickness(4, 0, 0, 0), Background = Brushes.Transparent };
                holder.SetBinding(ToolTipProperty, new Binding { Source = d.DisplayName });
                end.Children.Add(holder);
            }
        }

        /// <summary>Goes to the window, switching desktop first when it is on another one (1845B "Show all desktops").</summary>
        private static void GoTo(OpenWindow w)
        {
            var service = Desktops;
            if (service == null) { WindowWatcher.BringToFront(w.Handle); return; }
            service.GoToWindow(w.Handle, () => WindowWatcher.BringToFront(w.Handle));
        }

        /// <summary>2201A "Move to desktop" (each other desktop, and New desktop) and 2200A "Show this window / Show
        /// <i>program</i> on every desktop".</summary>
        /// <param name="programName">Null on a window line (only the window's own lines).</param>
        private void AddDesktopItems(List<object> items, List<OpenWindow> windows, string programName)
        {
            var service = Desktops;
            if (service == null || service.Reach == DesktopReach.None || windows.Count == 0) return;
            bool manage = service.CanManage;
            string why = manage ? null : $"Not available on this Windows (build {service.WindowsBuild}) yet";
            items.Add(new Separator());

            var move = new MenuItem { Header = "Move to desktop", IsEnabled = manage };
            if (why != null) { move.ToolTip = why; ToolTipService.SetShowOnDisabled(move, true); }
            var on = new HashSet<Guid>(windows.Where(w => w.DesktopId.HasValue).Select(w => w.DesktopId.Value));
            foreach (DesktopInfo d in service.Desktops)
            {
                if (on.Count == 1 && on.Contains(d.Id)) continue;   // where it already is
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                FrameworkElement icon = DesktopIcon.Make(d.Number, d.IsCurrent, "RodaBarText", "RodaSurfaceBack", 20);
                icon.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(icon);
                var name = new TextBlock { Text = d.DisplayName, VerticalAlignment = VerticalAlignment.Center };
                AutoTranslate.SetKeep(name, true);
                row.Children.Add(name);
                var mi = new MenuItem { Header = row };
                Roda.Common.Localization.AccessibleNames.Say(mi, d.DisplayName);   // not the number drawn in the icon
                DesktopInfo target = d;
                mi.Click += (s, e) => { foreach (OpenWindow w in windows) service.MoveWindow(w.Handle, target); };
                move.Items.Add(mi);
            }
            if (move.Items.Count > 0) move.Items.Add(new Separator());
            move.Items.Add(Item("New desktop", true, () =>
            {
                DesktopInfo d = service.Create(switchTo: false);   // Roda stays where you are (2201A)
                if (d != null) foreach (OpenWindow w in windows) service.MoveWindow(w.Handle, d);
            }));
            items.Add(move);

            // the same two lines as the menu bar's front-program menu (W3): EveryDesktopLines
            foreach (EveryDesktopLine line in EveryDesktopLines.Build(service, windows[0].Handle, windows.Count == 1, programName, manage))
            {
                var mi = new MenuItem { Header = line.Text, IsEnabled = line.Enabled, IsCheckable = true, IsChecked = line.Checked };
                mi.OnTick(() => line.Set(mi.IsChecked));
                items.Add(mi);
            }
        }
    }
}
