using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.VirtualDesktops
{
    /// <summary>"Move to desktop" (2201A) and the two "on every desktop" lines (2200A) for a window, as the menu bar's
    /// front-program menu and the window bar's right-click menu show them: one piece of code for both.</summary>
    public static class DesktopMenuLines
    {
        /// <param name="program">What the program calls itself, for "Show X on every desktop"; null or empty when unknown.</param>
        /// <returns>The lines to add (none when Windows gives no desktops).</returns>
        public static List<object> Build(IntPtr h, string program)
        {
            var items = new List<object>();
            DesktopService service = DesktopService.Start();
            if (service.Reach == DesktopReach.None) return items;
            bool manage = service.CanManage;
            var move = new MenuItem { Header = "Move to desktop", IsEnabled = manage };
            if (!manage)
            {
                move.ToolTip = $"Not available on this Windows (build {service.WindowsBuild}) yet";
                ToolTipService.SetShowOnDisabled(move, true);
            }
            IScreenDesktops screens = ScreenDesktops.Current is { Active: true } active ? active : null;
            Guid? on = screens?.DesktopOf(h) ?? service.DesktopOf(h);
            // Windows' desktops and the screens' own, in one row of numbers
            IEnumerable<(DesktopInfo Desktop, Action Move)> targets = service.Desktops.Select(d => (d, (Action)(() =>
            {
                screens?.MoveToMain(h);
                service.MoveWindow(h, d);
            }))).Concat((screens?.All ?? Array.Empty<DesktopInfo>()).Select(d => (d, (Action)(() => screens.MoveWindow(h, d.Id)))));
            foreach (var (d, go) in targets.OrderBy(t => t.Desktop.Number))
            {
                if (on == d.Id) continue;   // not where it already is
                MenuItem desktop = Action(d.DisplayName, go);
                AutoTranslate.SetKeep(desktop, true);
                move.Items.Add(desktop);
            }
            if (move.Items.Count > 0) move.Items.Add(new Separator());
            move.Items.Add(Action("New desktop", () =>
            {
                DesktopInfo d = service.Create(switchTo: false);   // Roda stays where you are, as in 2201A
                if (d == null) return;
                screens?.MoveToMain(h);
                service.MoveWindow(h, d);
            }));
            items.Add(move);

            // 2200A (11 Dec 2026, the UX review's W3): "Show this window on every desktop" and "Show <program> on every desktop" (EveryDesktopLines)
            foreach (EveryDesktopLine line in EveryDesktopLines.Build(service, h, windowLine: true, string.IsNullOrWhiteSpace(program) ? null : program, manage))
            {
                var mi = new MenuItem { Header = line.Text, IsEnabled = line.Enabled, IsCheckable = true, IsChecked = line.Checked };
                mi.OnTick(() => line.Set(mi.IsChecked));
                if (!manage) { mi.ToolTip = move.ToolTip; ToolTipService.SetShowOnDisabled(mi, true); }
                items.Add(mi);
            }
            return items;
        }

        private static MenuItem Action(string text, Action action)
        {
            var mi = new MenuItem { Header = text };
            mi.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex) { ShellLogger.Warning("Desktop menu: " + text + ": " + ex.Message); }
            };
            return mi;
        }
    }
}
