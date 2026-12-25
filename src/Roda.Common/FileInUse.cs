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
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.Common
{
    /// <summary>Deletes and moves files from the desktop. Windows' part that does it shows a box of its own when it fails and tells
    /// Roda nothing, so Roda looks first: a file that a program holds is not handed to Windows, and Roda's box names the program.</summary>
    public static class FileInUse
    {
        internal sealed record Found(string[] Free, string[] Held, List<FileHolder> Holders);

        public static void Delete(string file) => Run(new[] { file }, true, files => ShellHelper.SendToRecycleBin(files[0]));

        public static void Move(string[] files, string folder) =>
            Run(Leaving(files, folder), false, free => new FileOperationWorker().PerformOperation(FileOperation.Move, free, folder));

        /// <summary>For Windows' own menu, which deletes by itself: true when the file is held and Roda's box came instead.</summary>
        public static bool HoldsUpDelete(string file)
        {
            Found found = Look(new[] { file }, true);
            if (found.Held.Length == 0) return false;
            Show(found, true, () => Delete(file));
            return true;
        }

        private static async void Run(string[] files, bool delete, Action<string[]> operation)
        {
            Found found = await Task.Run(() => Look(files, delete));
            if (found.Free.Length > 0) operation(found.Free);
            if (found.Held.Length > 0) Show(found, delete, () => Run(found.Held, delete, operation));
        }

        /// <summary>The files that do not lie in the folder already: an icon dropped beside itself goes nowhere.</summary>
        internal static string[] Leaving(string[] files, string folder) =>
            files.Where(f => !Path.Combine(folder, Path.GetFileName(f)).Equals(f, StringComparison.OrdinalIgnoreCase)).ToArray();

        internal static Found Look(string[] files, bool delete)
        {
            var stopping = files.ToDictionary(f => f, f => FileHolders.Stopping(f, delete));
            string[] held = files.Where(f => stopping[f].Count > 0).ToArray();
            return new Found(files.Except(held).ToArray(), held, held.SelectMany(f => stopping[f]).DistinctBy(h => (h.Task.Pid, h.Task.Title)).ToList());
        }

        private static void Show(Found found, bool delete, Action again)
        {
            bool one = found.Held.Length == 1;
            string says = one
                ? string.Format(AutoTranslate.Text(delete ? "\"{0}\" was not deleted: a program has it open." : "\"{0}\" was not moved: a program has it open."), Path.GetFileName(found.Held[0]))
                : string.Format(AutoTranslate.Text("{0} files were not moved: programs have them open."), found.Held.Length);
            RodaMessage.ShowControl(says, AutoTranslate.Text(one ? "This file is in use" : "These files are in use"), RodaMessageImage.Warning,
                new FileInUseList(found, delete), AutoTranslate.Text("Try again"), null, answer => { if (answer == true) again(); });
        }
    }

    /// <summary>The programs that hold the files, each with End task; looks again every second while it is on screen.</summary>
    internal sealed class FileInUseList : UserControl
    {
        // a double-click on End task must not be End now as well
        private static readonly TimeSpan BeforeEndNow = TimeSpan.FromSeconds(2);

        private readonly string[] _files;
        private readonly bool _delete;
        private readonly Dictionary<int, (DateTime At, bool HasWindow)> _asked = new Dictionary<int, (DateTime, bool)>();
        private readonly StackPanel _rows = new StackPanel();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private List<FileHolder> _holders;
        private string _drawn;

        public FileInUseList(FileInUse.Found found, bool delete)
        {
            _files = found.Held;
            _delete = delete;
            _holders = found.Holders;
            Focusable = true;
            Margin = new Thickness(0, 12, 0, 0);
            Content = new ScrollViewer { Content = _rows, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _timer.Tick += async (s, e) =>
            {
                _timer.Stop();
                _holders = (await Task.Run(() => FileInUse.Look(_files, _delete))).Holders;
                Draw();
                if (IsLoaded) _timer.Start();
            };
            Loaded += (s, e) => _timer.Start();
            Unloaded += (s, e) => _timer.Stop();
            Draw();
        }

        private bool MayEndNow(int pid) => DateTime.UtcNow - _asked[pid].At > BeforeEndNow;

        private void Draw()
        {
            string now = string.Join(" ", _holders.Select(h => h.Task.Pid + (_asked.ContainsKey(h.Task.Pid) ? "asked" + MayEndNow(h.Task.Pid) : "")));
            if (now == _drawn) return;
            _drawn = now;
            _rows.Children.Clear();
            foreach (FileHolder holder in _holders) _rows.Children.Add(Row(holder));
            if (_holders.Count == 0)
                _rows.Children.Add(Text(AutoTranslate.Text("Nothing is in the way any more. Press Try again."), "DialogFontFamily", "LargeFontSize"));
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
                _ when !asked => null,
                _ => how.HasWindow ? "Asked to close. End now stops it at once; unsaved work is lost."
                    : "This program has no window to close. Use End now to stop it; unsaved work is lost.",
            };

            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            if (holder.Risk == EndRisk.Normal)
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
                Window.GetWindow(this).Topmost = false;   // the program may ask about unsaved work
                _asked[task.Pid] = (DateTime.UtcNow, TaskActions.EndGently(task));
                Draw();
            }
            else if (TaskActions.EndNow(task, false) == EndResult.Denied)
            {
                RodaMessage.ShowOkCancel(AutoTranslate.Text("Windows would not let Roda end this task. Try as administrator?"), AutoTranslate.Text("End now"),
                    RodaMessageImage.Warning, AutoTranslate.Text("Try as administrator"), null,
                    answer => { if (answer == true) TaskActions.EndAsAdministrator(new[] { task }); });
            }
        }
    }
}
