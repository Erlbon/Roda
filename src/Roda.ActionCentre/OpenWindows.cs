using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell;
using Roda.VirtualDesktops;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B; the owner: "add switching to open windows by name"): the open windows for the
    /// search fields, so typing a window's title or its program's name switches to it (an idea from LaunchyQt's Tasky
    /// plugin; Roda's own code). The same windows the app bar and RodaBar show (WindowWatcher: ManagedShell's list
    /// plus the classic taskbar rule), on every desktop, the most recently used first. UI thread only.
    /// </summary>
    public static class OpenWindows
    {
        private static WindowWatcher _watcher;

        /// <summary>The open windows whose title or program name holds every word, the one in front most recently
        /// first.</summary>
        public static List<OpenWindow> Find(ShellManager shell, string text, int max)
        {
            var words = (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0 || max <= 0) return new List<OpenWindow>();

            _watcher ??= new WindowWatcher(shell);
            List<OpenWindow> all;
            try { all = _watcher.Read(); }
            catch { return new List<OpenWindow>(); }

            Dictionary<IntPtr, int> order = ZOrder();
            return all
                .Where(w => Matches(w, words))
                .OrderBy(w => order.TryGetValue(w.Handle, out int z) ? z : int.MaxValue)
                .Take(max)
                .ToList();
        }

        /// <summary>1982C: every open window, as Find sees them. UI thread only.</summary>
        public static List<OpenWindow> All(ShellManager shell)
        {
            _watcher ??= new WindowWatcher(shell);
            return _watcher.Read();
        }

        /// <summary>Whether every word is in the window's title or its program's name (case ignored).</summary>
        public static bool Matches(OpenWindow w, string[] words)
        {
            string hay = (w.Title ?? "") + " " + (w.ProgramName ?? "");
            return words.All(word => hay.IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        /// <summary>Brings the window forward, going to its desktop first when it is on another one (as the app bar
        /// does, 1845B).</summary>
        public static void GoTo(IntPtr handle)
        {
            var desktops = DesktopService.Instance;
            if (desktops == null)
            {
                WindowWatcher.BringToFront(handle);
                return;
            }
            desktops.GoToWindow(handle, () => WindowWatcher.BringToFront(handle));
        }

        // Windows keeps its top-level windows in the order they were last in front (the z-order): the top one is the
        // one used last. That is the order the search lists them in.
        private static Dictionary<IntPtr, int> ZOrder()
        {
            var order = new Dictionary<IntPtr, int>();
            int i = 0;
            for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero && i < 5000; h = GetWindow(h, GW_HWNDNEXT))
            {
                order[h] = i++;
            }
            return order;
        }

        private const uint GW_HWNDNEXT = 2;

        [DllImport("user32.dll")]
        private static extern IntPtr GetTopWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
    }
}
