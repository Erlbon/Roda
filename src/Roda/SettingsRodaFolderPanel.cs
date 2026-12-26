using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
#if !RODAPE
using System.Diagnostics;
using Roda.Places;
#endif

namespace Roda
{
    // Roda addition (13 Dec 2026, 2772A 2773, ROADMAP 3al step 3): the General page's "Roda's folder" line. Change...
    // picks any folder on any drive; Roda checks it (room, no clash, not inside itself), asks once, closes what runs
    // from the folder, moves everything with progress, rewrites the paths other files keep, and starts again. A Roda that
    // runs from the folder's System hands the move to its copy in the new place (2777A, RodaFolderHandover). Desktop
    // build only: a RodaPE is rebuilt, not moved.
    public partial class SettingsUI
    {
#if !RODAPE
        private TextBlock _txtRodaFolder, _txtRodaFolderStatus;
        private Button _btnRodaFolder, _btnRodaFolderCancel;
        private CancellationTokenSource _folderCancel;
#endif

        private void loadRodaFolder()
        {
#if RODAPE
            pnlRodaFolder.Visibility = Visibility.Collapsed;
#else
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 4, 5, 2) };
            _txtRodaFolder = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            row.Children.Add(_txtRodaFolder);
            _btnRodaFolder = new Button { Content = DisplayString.Translate("Change..."), Padding = new Thickness(10, 2, 10, 2),
                ToolTip = DisplayString.Translate("Pick any folder on any drive. Roda moves everything in its folder there and starts again.") };
            _btnRodaFolder.Click += async (s, e) => await changeRodaFolder();
            row.Children.Add(_btnRodaFolder);
            _btnRodaFolderCancel = new Button { Content = DisplayString.Translate("Cancel"), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0), Visibility = Visibility.Collapsed };
            _btnRodaFolderCancel.Click += (s, e) => _folderCancel?.Cancel();
            row.Children.Add(_btnRodaFolderCancel);
            pnlRodaFolder.Children.Add(row);

            pnlRodaFolder.Children.Add(new TextBlock
            {
                Text = DisplayString.Translate("Roda itself, your settings, machines, QEMU, Android apps and Spokes are kept here."),
                Margin = new Thickness(5, 0, 5, 2), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8,
            });
            _txtRodaFolderStatus = new TextBlock { Margin = new Thickness(5, 0, 5, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8 };
            pnlRodaFolder.Children.Add(_txtRodaFolderStatus);
            showRodaFolder();
#endif
        }

#if !RODAPE
        private void showRodaFolder() =>
            _txtRodaFolder.Text = string.Format(DisplayString.Translate("Roda's folder: {0}"), RodaFolder.Root);

        private static string T(string text, params object[] args) => string.Format(DisplayString.Translate(text), args);

        private async Task changeRodaFolder()
        {
            string from = RodaFolder.Root;
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = DisplayString.Translate("Roda's folder") };
            string parent = Path.GetDirectoryName(from);
            if (parent != null && Directory.Exists(parent)) dlg.InitialDirectory = parent;
            if (dlg.ShowDialog(this) != true) return;
            string to = RodaFolderMove.Target(dlg.FolderName);

            _btnRodaFolder.IsEnabled = false;
            _txtRodaFolderStatus.Text = T("Looking at what is in {0}...", from);
            var measure = await Task.Run(() => RodaFolderMove.Measure(from));
            var problem = await Task.Run(() => RodaFolderMove.Check(from, to, measure));
            _btnRodaFolder.IsEnabled = true;
            if (problem != null)
            {
                _txtRodaFolderStatus.Text = T("Not changed: {0}", T(problem.Text, problem.Args));
                return;
            }

            bool empty = !Directory.Exists(from) || !Directory.EnumerateFileSystemEntries(from).Any();
            if (empty)
            {
                RodaFolder.Choose(to);
                showRodaFolder();
                _txtRodaFolderStatus.Text = T("Roda's folder is now {0}.", to);
                ShellLogger.Info($"Roda folder: chosen {to} (the old {from} was empty)");
                return;
            }

            var running = await Task.Run(() =>
            {
                var all = RodaFolderMove.RunningFrom(from);
                var helpers = McpHost.HelperIds(from);   // not listed: they end at once, with no word of it
                var parts = all.ToLookup(p => helpers.Contains(p.Id));
                foreach (Process helper in parts[true]) helper.Dispose();
                return parts[false].ToList();
            });
            if (running.Any(p => p.ProcessName.StartsWith("qemu-system", StringComparison.OrdinalIgnoreCase)))
            {
                _txtRodaFolderStatus.Text = DisplayString.Translate("Not moved: a machine is running. Shut it down first, then try again.");
                running.ForEach(p => p.Dispose());
                return;
            }

            // 2777A: a Roda that runs from the folder hands the move to its copy in the new place, which closes the rest
            bool handOver = RodaFolder.FromProgram != null;
            var own = handOver ? await Task.Run(() => RodaFolderMove.RunningFrom(RodaFolder.SystemFolder)) : new List<Process>();
            var others = running.Where(p => !own.Any(o => o.Id == p.Id)).Select(p => p.ProcessName).Distinct().ToList();
            own.ForEach(p => p.Dispose());

            string text = T("Roda moves {0} from {1} to {2}, then starts again.", RodaFolderMove.SizeText(measure.Bytes), from, to);
            if (others.Count > 0)
                text += " " + T("These close first: {0}.", string.Join(", ", others));
            if (measure.Unreadable.Count > 0)
            {
                string names = string.Join(", ", measure.Unreadable.Select(Path.GetFileName));
                text += " " + (RodaFolderMove.SameDrive(from, to) ? T("Another account's folders move along: {0}.", names) : T("Another account's folders stay in {0}: {1}.", from, names));
            }

            if (handOver) running.ForEach(p => p.Dispose());
            RodaMessage.ShowOkCancel(this, text, DisplayString.Translate("Roda's folder"), RodaMessageImage.Default,
                DisplayString.Translate("Move"), DisplayString.Translate("Cancel"),
                async result =>
                {
                    if (result == true && handOver) await handOverRodaFolder(from, to);
                    else if (result == true) await moveRodaFolder(from, to, measure, running);
                    else running.ForEach(p => p.Dispose());
                });
        }

        /// <summary>2777A: copies System to the new place with progress, starts that copy to move the rest, and closes.</summary>
        private async Task handOverRodaFolder(string from, string to)
        {
            string system = RodaFolder.SystemFolder, copy = Path.Combine(to, RodaFolder.SystemName);
            _btnRodaFolder.IsEnabled = false;
            _folderCancel = new CancellationTokenSource();
            _btnRodaFolderCancel.Visibility = Visibility.Visible;
            string total = RodaFolderMove.SizeText(await Task.Run(() => RodaFolderMove.Measure(system).Bytes));
            var progress = new Progress<long>(done =>
                _txtRodaFolderStatus.Text = T("Copying Roda to {0}: {1} of {2}...", to, RodaFolderMove.SizeText(done), total));
            try
            {
                var token = _folderCancel.Token;
                await Task.Run(() => RodaFolderMove.CopyFolder(system, copy, progress, token));
                var start = new ProcessStartInfo(Path.Combine(copy, "Roda.exe")) { UseShellExecute = false };
                foreach (string a in new[] { "/move-folder", from, to }) start.ArgumentList.Add(a);
                _btnRodaFolderCancel.Visibility = Visibility.Collapsed;
                _txtRodaFolderStatus.Text = T("Starting...");
                using var mover = Process.Start(start);
                await Task.Run(() => mover.WaitForInputIdle(60000));   // its window is up: no empty screen in between
            }
            catch (Exception e) when (e is OperationCanceledException || e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception
                || e is InvalidOperationException)   // the copy ended at once
            {
                if (!(e is OperationCanceledException)) ShellLogger.Warning($"Roda folder: Roda could not be copied to {copy}: {e.Message}");
                if (Directory.Exists(copy)) RodaFolderMove.Delete(copy);
                try { Directory.Delete(to); } catch (Exception d) when (d is IOException || d is UnauthorizedAccessException) { }
                _txtRodaFolderStatus.Text = e is OperationCanceledException
                    ? T("Not moved: you cancelled. Everything is still in {0}.", from)
                    : T("Not moved: {0} Everything is still in {1}.", e.Message, from);
                return;
            }
            finally
            {
                _btnRodaFolderCancel.Visibility = Visibility.Collapsed;
                _btnRodaFolder.IsEnabled = true;
            }
            ShellLogger.Info($"Roda folder: {copy} moves the rest of {from} to {to}; this copy closes");
            _languageDrawn = _settings.Language; // the Roda that takes over draws it; no restart from the old folder
            Watchdog.EndWithRoda();
            _rodaApplication.ExitRoda();
            // Still running half a minute later: Roda did not close after all, so the watchdog is to help at its next end again
            await Task.Delay(TimeSpan.FromSeconds(30));
            Watchdog.KeepWatching();
        }

        private async Task moveRodaFolder(string from, string to, FolderMeasure measure, List<Process> running)
        {
            _btnRodaFolder.IsEnabled = false;
            string still = await Task.Run(() => { McpHost.EndHelpers(from); return RodaFolderHandover.CloseAll(running); });
            if (still != null)
            {
                _txtRodaFolderStatus.Text = T("Not moved: {0} is still running. Close it, then try again.", still);
                _btnRodaFolder.IsEnabled = true;
                return;
            }

            _folderCancel = new CancellationTokenSource();
            _btnRodaFolderCancel.Visibility = Visibility.Visible;
            string total = RodaFolderMove.SizeText(measure.Bytes);
            var progress = new Progress<long>(done =>
                _txtRodaFolderStatus.Text = T("Moving to {0}: {1} of {2}...", to, RodaFolderMove.SizeText(done), total));
            _txtRodaFolderStatus.Text = T("Moving to {0}...", to);
            List<string> left;
            try
            {
                var token = _folderCancel.Token;
                left = await Task.Run(() => RodaFolderMove.Move(from, to, measure, progress, token));
            }
            catch (OperationCanceledException)
            {
                _txtRodaFolderStatus.Text = T("Not moved: you cancelled. Everything is still in {0}.", from);
                return;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Roda folder: the move from {from} to {to} failed: {e.Message}");
                _txtRodaFolderStatus.Text = T("Not moved: {0} Everything is still in {1}.", e.Message, from);
                return;
            }
            finally
            {
                _btnRodaFolderCancel.Visibility = Visibility.Collapsed;
                _btnRodaFolder.IsEnabled = true;
            }

            RodaFolderHandover.AfterMove(from, to);
            foreach (string f in left) ShellLogger.Warning($"Roda folder: left in the old place (this account may not read it): {f}");

            _rodaApplication.RestartRoda();
        }
#endif
    }
}
