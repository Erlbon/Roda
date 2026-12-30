// Roda addition (7 Dec 2026, card 2199A). Licensed under the Apache License 2.0, like the rest of this tree.
// RodaBar follows Windows' own taskbar setting for virtual desktops (Settings, System, Multitasking, Desktops: "On the
// taskbar, show all the open windows"): this desktop's windows only, or every desktop's, where a window from another
// desktop carries that desktop's small icon and a click goes to that desktop. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ManagedShell.WindowsTasks;
using Roda.VirtualDesktops;

namespace Roda.Taskbar
{
    public partial class RodaBar
    {
        private static DesktopService Desktops => DesktopService.Instance ?? DesktopService.Start();

        /// <summary>ManagedShell does not hear Roda's own windows being hidden and shown, so a room that goes with another
        /// screen's own desktop is looked at here.</summary>
        private static void LookAtRoom(ApplicationWindow w)
        {
            if (RoomOf(w.Handle) == w.Handle && (!Roda.Interop.WindowInterop.IsCloaked(w.Handle) || ScreenDesktops.Current?.DesktopOf(w.Handle) != null))
                w.SetShowInTaskbar();
        }

        private void DesktopFilter(List<IntPtr> wanted)
        {
            DesktopService service = Desktops;
            if (service == null || service.Desktops.Count < 2) return;
            if (service.TaskbarShowsAllDesktops)
            {
                var have = new HashSet<IntPtr>(wanted);
                foreach (IntPtr h in service.WindowsOnOtherDesktops())
                {
                    if (have.Add(h)) wanted.Add(h);
                }
            }
            else
            {
                Guid? current = service.Current?.Id;
                wanted.RemoveAll(h =>
                {
                    Guid? d = service.DesktopOf(h);
                    return d.HasValue && current.HasValue && d != current && !service.IsOnEveryDesktop(h);
                });
            }
        }

        private void UpdateDesktopMark(RodaBarEntry entry)
        {
            DesktopService service = Desktops;
            int number = 0;
            string name = null;
            if (service != null && service.Desktops.Count > 1)
            {
                DesktopInfo d = service.DesktopInfoOf(entry.Handle);
                if (d != null && !d.IsCurrent && !service.IsOnEveryDesktop(entry.Handle))
                {
                    number = d.Number;
                    name = d.DisplayName;
                }
            }
            if (number == entry.DesktopNumber && (number == 0) == (entry.DesktopMark == null)) return;
            entry.DesktopNumber = number;
            if (number == 0)
            {
                entry.DesktopMark = null;
                return;
            }
            FrameworkElement icon = DesktopIcon.Make(number, filled: false, "RodaBarText", "RodaBarRise", 16);
            icon.ToolTip = $"On {name}";
            entry.DesktopMark = icon;
        }
    }
}
#endif
