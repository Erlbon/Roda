// Roda addition (13 Dec 2026, 2776A 2777A; ROADMAP 3al step 5). Licensed under the Apache License 2.0, like the rest
// of this tree. Desktop build only: a RodaPE is rebuilt, not moved.
//
// Roda runs from <Roda folder>\System (2775A). At every start such a Roda makes what Windows keeps name this copy, for
// the folder may have been moved or copied: the Folder note, the logon shell, the sign-in start, the Start-menu folder
// and the uninstall entry (the cursors and the .apk link follow by themselves). The setup runs "Roda.exe /follow-roda"
// after an install, so the old place is never started again.
//
// Changing the folder while Roda runs from it (2777A): the running Roda copies System to the new place and closes; that
// copy, started with "/move-folder <from> <to>", moves everything else in a window of its own with progress and Cancel,
// deletes the old System and starts Roda from the new place with "/moved-from=<from>"; that Roda rewrites the paths
// other files keep (AfterMove). On Cancel or an error everything is still in the old place, the old Roda starts again
// and the copy deletes itself.
#if !RODAPE
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Machines;
using Roda.Places;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    internal static class RodaFolderHandover
    {
        private const string MoveArg = "/move-folder";
        private const string MovedArg = "/moved-from=";
        private const string FollowArg = "/follow-roda";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Roda";
        private const string InstallDirValue = "Install_Dir";

        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            if (args.Length >= 1 && args[0].Equals(FollowArg, StringComparison.OrdinalIgnoreCase))
            {
                FollowRoda();
                return true;
            }
            if (args.Length >= 3 && args[0].Equals(MoveArg, StringComparison.OrdinalIgnoreCase))
            {
                exitCode = RunMoveWindow(args[1], args[2]);
                return true;
            }
            return false;
        }

        /// <summary>The folder the copy that moved everything came from ("/moved-from=&lt;from&gt;"), or null.</summary>
        internal static string MovedFrom(string[] args) =>
            args.FirstOrDefault(a => a.StartsWith(MovedArg, StringComparison.OrdinalIgnoreCase))?.Substring(MovedArg.Length).Trim('"');

        /// <summary>At start, in the background: what Windows keeps follows this copy, and after a move the paths in
        /// Roda's own files follow too (on <paramref name="dispatch"/>'s thread).</summary>
        internal static void AtStart(string movedFrom, Action<Action> dispatch)
        {
            if (RodaFolder.FromProgram == null) return;   // a build being tested names nothing
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { FollowRoda(); }
                catch (Exception e) { ShellLogger.Warning($"Roda folder: Windows' entries could not follow this copy: {e.Message}"); }
                if (movedFrom != null) dispatch(() => AfterMove(movedFrom, RodaFolder.Root));
            });
        }

        /// <summary>The Folder note, the logon shell, the sign-in start, the Start-menu folder, the uninstall entry and
        /// Install_Dir name this copy of Roda.</summary>
        internal static void FollowRoda()
        {
            if (RodaFolder.FromProgram == null) return;
            if (RodaFolder.NoteWhereRodaRuns()) ShellLogger.Info($"Roda folder: the note names {RodaFolder.Root} now (Roda runs from there)");
            if (ShellSwitch.FollowRoda()) ShellLogger.Info($"Roda folder: the logon shell names {Environment.ProcessPath} now");
            SignInStart.FollowRoda();

            string here = AppContext.BaseDirectory.TrimEnd('\\');
            string before;
            using (var key = Registry.CurrentUser.OpenSubKey(RodaFolder.ChoiceKey))
                before = (key?.GetValue(InstallDirValue) as string)?.TrimEnd('\\');
            if (before == null || before.Equals(here, StringComparison.OrdinalIgnoreCase)) return;

            int links = AndroidShortcuts.Rebase(before, here, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), RodaFolder.Name));
            using (var uninstall = Registry.CurrentUser.OpenSubKey(UninstallKey, true))
            {
                if (uninstall != null)
                    foreach (string name in new[] { "DisplayIcon", "InstallLocation", "UninstallString" })
                        if (uninstall.GetValue(name) is string value) uninstall.SetValue(name, RodaFolderMove.RebaseText(value, before, here));
            }
            using (var key = Registry.CurrentUser.CreateSubKey(RodaFolder.ChoiceKey))
                key.SetValue(InstallDirValue, here);
            ShellLogger.Info($"Roda folder: Roda was in {before}; the Start-menu folder ({links} shortcuts), the uninstall entry and Install_Dir name {here} now");
        }

        /// <summary>2772A: after the Roda folder moved, the paths kept elsewhere name the new place: the note, part
        /// records, Spokes' registry records, machine.json, Android shortcuts and the Aesop Fenestra setting.</summary>
        internal static void AfterMove(string from, string to)
        {
            RodaFolder.Choose(to);
            Roda.MenuBar.Spokes.SpokeManager.Instance.Rebase(from, to);
            var failed = RodaDrive.AfterMove(from, to);
            Settings.Instance.AesopFenestraPath = RodaFolderMove.Rebase(Settings.Instance.AesopFenestraPath, from, to);
            ShellLogger.Info($"Roda folder: moved {from} to {to}");
            foreach (string f in failed) ShellLogger.Warning($"Roda folder: not changed to the new place: {f}");
        }

        /// <summary>Asks each program to close (its window), ends those with no window (adb), and waits. Returns the
        /// name of one still running, or null.</summary>
        internal static string CloseAll(List<Process> running)
        {
            foreach (var p in running)
            {
                try
                {
                    if (!p.CloseMainWindow()) p.Kill();
                }
                catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            }
            string still = null;
            foreach (var p in running)
            {
                try { if (!p.WaitForExit(10000)) still ??= p.ProcessName; }
                catch (InvalidOperationException) { }
                p.Dispose();
            }
            return still;
        }

        private static string T(string text, params object[] args) => string.Format(DisplayString.Translate(text), args);

        private static int RunMoveWindow(string from, string to)
        {
            RodaFolder.RootOverride = from;   // the language and the settings are still in the old place
            Environment.CurrentDirectory = Path.GetTempPath();   // the old System, where it started, cannot go while it is current
            return WebAppLauncher.OneWindowApplication().Run(new MoveWindow(from, to));
        }

        private static void StartRoda(string folder, string movedFrom)
        {
            string system = Path.Combine(folder, RodaFolder.SystemName);
            var start = new ProcessStartInfo(Path.Combine(system, "Roda.exe")) { UseShellExecute = false, WorkingDirectory = system };
            start.ArgumentList.Add("/restart=true");
            if (movedFrom != null) start.ArgumentList.Add(MovedArg + movedFrom);
            Process.Start(start)?.Dispose();
        }

        private sealed class MoveWindow : Window
        {
            private readonly string _from, _to;
            private readonly ProgressBar _bar = new ProgressBar { Height = 12, Maximum = 1, Margin = new Thickness(0, 12, 0, 6) };
            private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
            private readonly TextBlock _note = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
            private readonly Button _button = new Button { MinWidth = 90, Padding = new Thickness(12, 3, 12, 3), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
            private bool _working = true;
            private Func<Task> _again;   // set when the new Roda could not be started: the button tries once more
            private int _notesWritten;

            public MoveWindow(string from, string to)
            {
                _from = from;
                _to = to;
                Title = T("Moving Roda");
                Width = 480;
                SizeToContent = SizeToContent.Height;
                ResizeMode = ResizeMode.NoResize;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                Topmost = true;
                _note.Text = T("Roda starts again from {0} when this is done. Your programs keep running.", to);
                _button.Content = T("Cancel");
                _button.Click += (s, e) => { if (_working) _cancel.Cancel(); else if (_again != null) _ = _again(); else Close(); };
                var panel = new StackPanel { Margin = new Thickness(18) };
                panel.Children.Add(new TextBlock { Text = from + "  →  " + to, FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                panel.Children.Add(_bar);
                panel.Children.Add(_status);
                panel.Children.Add(_note);
                panel.Children.Add(_button);
                SetResourceReference(StyleProperty, "RodaDialogWindow");
                _bar.SetResourceReference(StyleProperty, "RodaProgressBar");
                Content = panel;
                SourceInitialized += (s, e) => WindowsMode.SetTitleBar(new System.Windows.Interop.WindowInteropHelper(this).Handle, dark: true);   // as its colours: no theme is loaded here
                Loaded += async (s, e) => await Run();
                Closing += (s, e) =>
                {
                    if (!_working) return;
                    e.Cancel = true;   // the cross is Cancel while moving
                    _cancel.Cancel();
                };
            }

            private async Task Run()
            {
                string failed = null;
                List<string> left = null;
                try
                {
                    _status.Text = T("Waiting for Roda to close...");
                    string still = await Task.Run(() => CloseFrom(_from));
                    if (still != null) throw new IOException(T("{0} is still running. Close it, then try again.", still));
                    var measure = await Task.Run(() =>
                    {
                        var m = RodaFolderMove.Measure(_from);
                        m.Bytes -= RodaFolderMove.Measure(Path.Combine(_from, RodaFolder.SystemName)).Bytes;
                        return m;
                    });
                    string total = RodaFolderMove.SizeText(measure.Bytes);
                    _status.Text = T("Moving to {0}...", _to);
                    var progress = new Progress<long>(done =>
                    {
                        _bar.Value = measure.Bytes == 0 ? 1 : (double)done / measure.Bytes;
                        _status.Text = T("{0} of {1}", RodaFolderMove.SizeText(done), total);
                    });
                    var token = _cancel.Token;
                    left = await Task.Run(() => RodaFolderMove.Move(_from, _to, measure, progress, token, RodaFolder.SystemName));
                }
                catch (OperationCanceledException)
                {
                    failed = T("Not moved: you cancelled. Everything is still in {0}.", _from);
                }
                catch (Exception e)   // this helper has no dispatcher handler: any error is shown, never a vanished window (card 3427)
                {
                    failed = T("Not moved: {0} Everything is still in {1}.", e.Message, _from);
                }

                if (failed != null)
                {
                    _working = false;
                    _status.Text = failed;
                    _note.Text = "";
                    _button.Content = T("Start Roda");   // closes the window, which starts the old Roda
                    Closing += (s, e) => GoBack();
                    return;
                }

                var notes = left.Select(f => $"Left in the old place (this account may not read it): {f}").ToList();
                await StartNewRodaAndFinish(left, notes, Path.Combine(_from, RodaFolder.SystemName));
            }

            /// <summary>The new Roda starts first: if it cannot, both copies stay and nothing is deleted (card 3427). Then the
            /// window offers "Try again" (the old Roda is no use: its settings have moved), and with no desktop left Explorer
            /// is started, so there is a screen to press it on.</summary>
            private async Task StartNewRodaAndFinish(List<string> left, List<string> notes, string oldSystem)
            {
                try
                {
                    StartRoda(_to, _from);
                }
                catch (Exception e)
                {
                    _working = false;
                    bool explorer = !WindowsAppsHost.AnotherShell();
                    if (explorer) await Task.Run(Watchdog.StartExplorer);
                    _status.Text = T("Roda is moved to {0} but could not be started: {1} The old copy is still in {2}.", _to, e.Message, _from)
                        + (explorer ? " " + T("Explorer is your desktop until Roda starts.") : "");
                    _note.Text = "";
                    _button.Content = T("Try again");
                    _again = () => StartNewRodaAndFinish(left, notes, oldSystem);
                    WriteNotes(notes);
                    return;
                }
                _again = null;
                try
                {
                    await Task.Run(() => RodaFolderMove.Delete(oldSystem));
                    Directory.Delete(_from);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    notes.Add($"{oldSystem} or {_from} stays: {e.Message}");
                }
                WriteNotes(notes);
                _working = false;
                var files = left.Where(File.Exists).Select(f => Path.GetRelativePath(_from, f)).ToList();   // the folders were named before the move
                if (files.Count == 0)
                {
                    Close();
                    return;
                }
                _status.Text = T("Roda is moved to {0}. Still in {1}, because this account may not read it: {2}", _to, _from, string.Join(", ", files));
                _note.Text = "";
                _button.Content = T("Close");
            }

            /// <summary>After a cancel or an error: the old Roda starts again, and this copy deletes itself once it ended.</summary>
            private void GoBack()
            {
                StartRoda(_from, null);
                string copy = Path.Combine(_to, RodaFolder.SystemName);
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 4 127.0.0.1 >nul & rd /s /q \"{copy}\" & rd \"{_to}\"")
                    { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
            }

            /// <summary>Roda's own copies in the old System end by themselves (the old Roda is closing, its watchdog
            /// follows it); then whatever else runs from the old folder is closed.</summary>
            private static string CloseFrom(string from)
            {
                string system = Path.Combine(from, RodaFolder.SystemName);
                McpHost.EndHelpers(from);   // a helper of the AI programs stays open for days: it does not end by itself
                var waited = Stopwatch.StartNew();
                while (waited.Elapsed < TimeSpan.FromSeconds(20))
                {
                    var own = RodaFolderMove.RunningFrom(system);
                    bool any = own.Count > 0;
                    own.ForEach(p => p.Dispose());
                    if (!any) break;
                    Thread.Sleep(250);
                }
                return CloseAll(RodaFolderMove.RunningFrom(from));
            }

            /// <summary>What did not move goes in a note beside the new place's logs, for the log reader.</summary>
            private void WriteNotes(List<string> notes)
            {
                var fresh = notes.Skip(_notesWritten).ToList();   // a second go after "Try again" writes only what was not written
                _notesWritten = notes.Count;
                if (fresh.Count == 0) return;
                try
                {
                    string logs = Path.Combine(_to, RodaFolder.HomeName, Environment.UserName, "Logs");
                    Directory.CreateDirectory(logs);
                    File.AppendAllLines(Path.Combine(logs, "roda-folder-move.txt"),
                        fresh.Select(n => $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {_from} -> {_to}: {n}"));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }
    }
}
#endif
