// Roda addition (25 Dec 2026, card 918). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using ManagedShell.Common.Helpers;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Enums;
using Roda.Common.Loading;
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.Common
{
    /// <summary>Deletes and moves files from the desktop. Windows' part that does it shows a box of its own when it fails and tells
    /// Roda nothing, so Roda looks first: a file that a program holds is not handed to Windows, and Roda's box names the program.</summary>
    public static class FileInUse
    {
        public static void Delete(string file) => Run(new[] { file }, null);

        public static void Move(string[] files, string folder) => Run(Leaving(files, folder), folder);

        /// <summary>For Windows' own menu, which deletes by itself: true when the file is held and Roda does it instead. Only the
        /// quick look is done here, on the window's thread.</summary>
        public static bool TakesOverDelete(string file)
        {
            if (!FileHolders.Stopped(file, true)) return false;
            Delete(file);
            return true;
        }

        /// <param name="folder">Where the files go; null: they are deleted.</param>
        private static async void Run(string[] files, string folder)
        {
            string[] held = await Task.Run(() => Held(files, folder));
            string[] free = files.Except(held).ToArray();
            if (free.Length > 0) HandToWindows(free, folder);
            if (held.Length == 0) return;
            Task<List<FileHolder>> naming = Task.Run(() => FileHolders.Of(held));   // about 0.1 s for each file
            await Task.WhenAny(naming, Task.Delay(500));
            if (naming.IsCompleted && naming.Result.Count == 0) HandToWindows(held, folder);   // nobody is named: Windows' own box says what it knows
            else Show(held, folder, naming);
        }

        private static void HandToWindows(string[] files, string folder)
        {
            if (folder == null) ShellHelper.SendToRecycleBin(files[0]);
            else new FileOperationWorker().PerformOperation(FileOperation.Move, files, folder);
        }

        /// <summary>The files that do not lie in the folder already: an icon dropped beside itself goes nowhere.</summary>
        internal static string[] Leaving(string[] files, string folder) =>
            files.Where(f => !Path.Combine(folder, Path.GetFileName(f)).Equals(f, StringComparison.OrdinalIgnoreCase)).ToArray();

        internal static string[] Held(string[] files, string folder) => files.Where(f => FileHolders.Stopped(f, folder == null || IsOnAnotherDrive(f, folder))).ToArray();

        /// <summary>A move to another drive is a copy, and then a delete.</summary>
        internal static bool IsOnAnotherDrive(string file, string folder) =>
            !string.Equals(Path.GetPathRoot(file), Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase);

        private static void Show(string[] held, string folder, Task<List<FileHolder>> naming)
        {
            bool one = held.Length == 1;
            string says = one
                ? string.Format(AutoTranslate.Text(folder == null ? "\"{0}\" was not deleted: a program has it open." : "\"{0}\" was not moved: a program has it open."), Path.GetFileName(held[0]))
                : string.Format(AutoTranslate.Text("{0} files were not moved: programs have them open."), held.Length);
            RodaMessage.ShowControl(says, AutoTranslate.Text(one ? "This file is in use" : "These files are in use"), RodaMessageImage.Warning,
                new FileInUseList(held, folder, naming), AutoTranslate.Text("Try again"), null, answer => { if (answer == true) Run(held, folder); });
        }
    }

    /// <summary>The programs that hold the files, each with End task; looks again every second while it is on screen.</summary>
    internal sealed class FileInUseList : UserControl
    {
        // a double-click on End task must not be End now as well
        private static readonly TimeSpan BeforeEndNow = TimeSpan.FromSeconds(2);

        private readonly Dictionary<int, (DateTime At, string Note)> _asked = new Dictionary<int, (DateTime, string)>();
        private readonly StackPanel _rows = new StackPanel();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private List<FileHolder> _holders;
        private bool _held = true;
        private string _drawn;

        public FileInUseList(string[] files, string folder, Task<List<FileHolder>> naming)
        {
            Focusable = true;
            Margin = new Thickness(0, 12, 0, 0);
            Content = new ScrollViewer { Content = _rows, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _timer.Tick += async (s, e) =>
            {
                _timer.Stop();
                (_held, _holders) = await Task.Run(() =>
                {
                    string[] held = FileInUse.Held(files, folder);
                    return (held.Length > 0, held.Length > 0 ? FileHolders.Of(held) : new List<FileHolder>());
                });
                Draw();
                if (IsLoaded) _timer.Start();
            };
            Loaded += (s, e) => { if (_holders != null) _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
            Name(naming);
        }

        private async void Name(Task<List<FileHolder>> naming)
        {
            var wait = new WaitLine();
            if (!naming.IsCompleted)
            {
                wait.Begin(AutoTranslate.Text("Finding out which program it is"));
                _rows.Children.Add(wait);
            }
            _holders = await naming;
            wait.End("");
            Draw();
            if (IsLoaded) _timer.Start();
        }

        private bool MayEndNow(int pid) => DateTime.UtcNow - _asked[pid].At > BeforeEndNow;

        private void Draw()
        {
            string now = _held + string.Join(" ", _holders.Select(h => h.Task.Pid + (_asked.TryGetValue(h.Task.Pid, out var how) ? "asked" + MayEndNow(h.Task.Pid) + how.Note : "")));
            if (now == _drawn) return;
            _drawn = now;
            _rows.Children.Clear();
            foreach (FileHolder holder in _holders) _rows.Children.Add(Row(holder));
            if (_holders.Count == 0)
                _rows.Children.Add(Text(AutoTranslate.Text(_held ? "Still in use. Windows does not say by which program." : "Nothing is in the way any more. Press Try again."), "DialogFontFamily", "LargeFontSize"));
        }

        private DockPanel Row(FileHolder holder)
        {
            RunningTask task = holder.Task;
            bool asked = _asked.TryGetValue(task.Pid, out var how);
            string note = holder.Risk switch
            {
                EndRisk.Core => "This is part of Windows. Ending it would stop Windows, so Roda does not offer it.",
                EndRisk.Roda => "This is Roda itself.",
                EndRisk.System => "This is a Windows service or system task. The Tasks window can end it.",
                _ when holder.IsExplorer => "This is a folder window, or Windows' own desktop. Close the folder window, then press Try again.",
                _ => how.Note,
            };

            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            if (holder.Risk == EndRisk.Normal && !holder.IsExplorer)
            {
                string label = AutoTranslate.Text(asked ? "End now" : "End task");
                var end = new Button { Content = label, IsEnabled = !asked || MayEndNow(task.Pid), Margin = new Thickness(12, 0, 0, 0) };
                end.SetResourceReference(StyleProperty, "RodaMessageButton");
                AutomationProperties.SetName(end, label + ": " + task.Title);
                end.Click += (s, e) => End(task);
                DockPanel.SetDock(end, Dock.Right);
                row.Children.Add(end);
            }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Text(task.Title, "DialogFontFamily", "LargeFontSize"));
            if (note != null) words.Children.Add(Text(AutoTranslate.Text(note), "SmallFontFamily", "MediumFontSize"));
            row.Children.Add(words);
            return row;
        }

        private static TextBlock Text(string text, string font, string size)
        {
            var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            AutoTranslate.SetKeep(block, true);
            block.SetResourceReference(TextBlock.FontFamilyProperty, font);
            block.SetResourceReference(TextBlock.FontSizeProperty, size);
            return block;
        }

        private void End(RunningTask task)
        {
            if (!_asked.ContainsKey(task.Pid))
            {
                _asked[task.Pid] = (DateTime.UtcNow, null);
                Draw();
                // the program comes in front, and the second click of a double-click must not land in its question
                var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime) };
                wait.Tick += (s, e) =>
                {
                    wait.Stop();
                    if (IsLoaded) AskToClose(task);
                };
                wait.Start();
            }
            else if (TaskActions.EndNow(task, false) == EndResult.Denied)
            {
                RodaMessage.ShowOkCancel(AutoTranslate.Text("Windows would not let Roda end this task. Try as administrator?"), AutoTranslate.Text("End now"),
                    RodaMessageImage.Warning, AutoTranslate.Text("Try as administrator"), null,
                    answer => { if (answer == true) TaskActions.EndAsAdministrator(new[] { task }); });
            }
        }

        private void AskToClose(RunningTask task)
        {
            if (!TaskList.Take().Exists(t => t.Pid == task.Pid && t.Started == task.Started)) return;   // it has ended: the next look takes its row away
            Window.GetWindow(this).Topmost = false;
            TaskWindows.BringToFront(task.Pid);   // what it asks about unsaved work must be seen
            string note = TaskActions.EndGently(task) ? "Asked to close. End now stops it at once; unsaved work is lost."
                : TaskWindows.Read().WithWindow.Contains(task.Pid) ? "Windows would not let Roda ask this program to close. End now stops it at once; unsaved work is lost."
                : "This program has no window to close. Use End now to stop it; unsaved work is lost.";
            _asked[task.Pid] = (_asked[task.Pid].At, note);
            Draw();
        }
    }
}
