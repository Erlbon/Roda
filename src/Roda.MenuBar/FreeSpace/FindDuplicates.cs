// Roda addition (16 Dec 2026, 3291B 3292A 3293B). Licensed under the Apache License 2.0, like the rest of this tree.
// Opens Spoke-Aliquid's "Find duplicates" window (RodaFind.exe --duplicates), from the Roda menu or from "Free up space
// on X:". czkawka_cli, which finds the duplicates, is a Spoke Manager part, fetched at once when it is not on this PC
// (as Free up space fetches PEroxide and gdu, 3072A). A menu click has no window of its own, so the fetch is shown in
// a small one with Stop.
#if !RODAPE
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common.Aliquid;
using Roda.Common.Loading;
using Roda.MenuBar.Spokes;

namespace Roda.MenuBar.FreeSpace
{
    public static class FindDuplicates
    {
        private static Window _getting;

        // async void: an exception here would reach the crash handler instead of a log line (card 3450)
        private static void OpenWindow(string exe, string work, string drive)
        {
            try { AliquidPrograms.OpenDuplicates(exe, work, drive); }
            catch (Exception ex) { ShellLogger.Warning($"Find duplicates: could not open the window: {ex.Message}"); }
        }

        /// <summary>On <paramref name="drive"/> ("C:\"), or with null in the user's own folders (3296A).</summary>
        public static async void Open(string drive)
        {
            if (_getting != null) { _getting.Activate(); return; }
            var manager = SpokeManager.Instance;
            var part = manager.Find("czkawka");
            string work = Path.Combine(Roda.Places.RodaFolder.LocalData, "Duplicates");
            if (part != null && manager.IsThere(part))
            {
                OpenWindow(Path.Combine(manager.FolderOf(part), part.Check), work, drive);
                return;
            }

            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var wheel = new RodaWheel { Margin = new Thickness(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Top, Progress = double.NaN };
            var stop = new Button { Content = "Stop", MinWidth = 80, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var line = new DockPanel();
            DockPanel.SetDock(wheel, Dock.Left);
            line.Children.Add(wheel);
            line.Children.Add(text);
            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(line);
            root.Children.Add(stop);
            var window = _getting = new Window { Title = "Find duplicates", Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = root };
            window.SetResourceReference(FrameworkElement.StyleProperty, "RodaDialogWindow");
            var cancel = new CancellationTokenSource();   // not disposed: Closed may cancel it after this method has ended
            stop.Click += (s, e) => window.Close();
            window.Closed += (s, e) => { cancel.Cancel(); _getting = null; };
            const string what = "czkawka, the free program that finds the duplicates,";
            text.Text = $"{what} is not on this PC. Getting it...";
            window.Show();

            string why;
            if (part == null)
            {
                ShellLogger.Warning("Find duplicates: czkawka is not on this PC, and Roda's list of parts has no czkawka");
                why = "it is not on Roda's list of parts yet";
            }
            else
            {
                try
                {
                    ShellLogger.Info($"Find duplicates: {part.Name} is not in {manager.FolderOf(part)}; getting it");
                    var lookup = await manager.LookUpAsync(part, cancel.Token);
                    if (lookup.File != null) text.Text = $"{what} is not on this PC. Getting it ({FreeSpaceRules.Size(lookup.File.Size)})...";
                    why = await manager.InstallAsync(part, new Progress<double>(p => wheel.Progress = p), cancel.Token);
                }
                catch (OperationCanceledException)
                {
                    why = "cancelled";
                }
            }
            if (why == "cancelled") return;   // Stop, or the window was closed
            if (why == null)
            {
                window.Close();
                OpenWindow(Path.Combine(manager.FolderOf(part), part.Check), work, drive);
                return;
            }
            ShellLogger.Warning($"Find duplicates: czkawka could not be fetched: {why}");
            wheel.Visibility = Visibility.Collapsed;
            text.Text = $"{what} is not on this PC, and Roda could not get it: {why}.";
            stop.Content = "Close";
        }
    }
}
#endif
