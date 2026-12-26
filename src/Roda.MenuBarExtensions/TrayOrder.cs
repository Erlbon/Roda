// Roda addition (card 874). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using ManagedShell.WindowsTray;
using Roda.Common;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The order of the program icons (874): the area's list is kept in the order the person gave (TrayIconOrder, in the
    /// setting TrayIconOrder), so the rail, the tray list, the room bars and the menu bar all follow it. An icon that comes
    /// for the first time stands last among the unpinned ones, where new icons stood before. Pinned icons keep the order of
    /// the Pinned setting, which Settings' own drag already saves. The sweep takes off the icons of programs that ended
    /// without taking theirs away: ManagedShell does it only when the pointer touches such an icon.
    /// </summary>
    internal sealed class TrayOrder
    {
        internal const string DragFormat = "RodaTrayIcon";
        private static readonly TimeSpan SweepEvery = TimeSpan.FromSeconds(5);

        internal static TrayOrder Current { get; private set; }

        private readonly NotificationArea _area;
        private readonly Settings _settings;
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

        /// <summary>Follows the area's icons from now on; call on the thread that owns the icons.</summary>
        internal static void Start(NotificationArea area, Settings settings) => Current = new TrayOrder(area, settings);

        internal TrayOrder(NotificationArea area, Settings settings)
        {
            _area = area;
            _settings = settings;
            // a change inside the list's own event is not allowed: the new icon is put in its place just after
            area.TrayIcons.CollectionChanged += (s, e) =>
            {
                if (e.Action == NotifyCollectionChangedAction.Add) _dispatcher.BeginInvoke(new Action(Arrange), DispatcherPriority.Background);
            };
            var sweep = new DispatcherTimer(SweepEvery, DispatcherPriority.Background, (s, e) => Sweep(), _dispatcher);
            sweep.Start();
            Arrange();
        }

        internal static string KeyOf(NotifyIcon icon) => TrayRailIcons.KeyOf(icon.Path, icon.Title);

        /// <summary>Puts the icons in the saved order.</summary>
        internal void Arrange()
        {
            NotifyIcon[] icons = _area.TrayIcons.ToArray();
            int[] order = TrayIconOrder.Arrange(icons.Select(KeyOf).ToArray(), _settings.TrayIconOrder);
            for (int to = 0; to < order.Length; to++)
            {
                int from = _area.TrayIcons.IndexOf(icons[order[to]]);
                if (from != to) _area.TrayIcons.Move(from, to);
            }
        }

        /// <summary>Takes off the icons whose window is gone (what ManagedShell's own check does when the pointer touches one).</summary>
        internal void Sweep()
        {
            foreach (NotifyIcon icon in _area.TrayIcons.Where(i => !IsWindow(i.HWnd)).ToList()) _area.TrayIcons.Remove(icon);
        }

        /// <summary>The icon dropped on another takes its place. Only within the same kind: pinned icons have their own order.</summary>
        internal void Drop(NotifyIcon moved, NotifyIcon onto)
        {
            if (moved == null || onto == null || moved == onto || moved.IsPinned != onto.IsPinned) return;
            if (moved.IsPinned)
            {
                moved.Pin(onto.PinOrder);
                _settings.PinnedNotifyIcons = _area.PinnedNotifyIcons;
                return;
            }
            _area.TrayIcons.Move(_area.TrayIcons.IndexOf(moved), _area.TrayIcons.IndexOf(onto));
            _settings.TrayIconOrder = TrayIconOrder.With(_settings.TrayIconOrder, _area.TrayIcons.Select(KeyOf).ToArray());
        }

        /// <summary>One place up (-1) or down (+1) among the icons shown in the list.</summary>
        internal void Step(NotifyIcon icon, int by)
        {
            NotifyIcon[] shown = _area.TrayIcons.Where(i => i.IsPinned == icon.IsPinned && !i.IsHidden && !TrayDoublesNow.IsDouble(i)).ToArray();
            int at = Array.IndexOf(shown, icon) + by;
            if (at >= 0 && at < shown.Length) Drop(icon, shown[at]);
        }

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    }
}
