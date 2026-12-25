// Roda addition (13 Dec 2026, 2773, ROADMAP 3al step 4). Licensed under the Apache License 2.0, like the rest of this tree.
// "Where should Roda keep its things?", asked the first time Roda puts something in its folder (a part from the Spokes
// page or the welcome, a new machine, the first Android app), and only while no folder is set (the owner: "if it is set,
// we don't have to bring up the question again"). A folder that already holds Roda's things is kept as the choice
// without asking: the first put happened before this question existed, and Settings can change it (2772A).
#if !RODAPE   // the four places that ask are the desktop build's
using Roda.Common;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Roda.Places;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public static class RodaFolderQuestion
    {
        /// <summary>True when Roda may go on and put things in its folder; false when the person cancelled.</summary>
        public static bool EnsureChosen(Window owner)
        {
            switch (RodaFolder.FirstPut(RodaFolder.IsChosen, RodaFolder.Root))
            {
                case FolderStep.Go:
                    return true;
                case FolderStep.KeepQuietly:
                    RodaFolder.Choose(RodaFolder.Root);
                    ShellLogger.Info($"Roda folder: kept {RodaFolder.Root}, which already holds Roda's things");
                    return true;
                default:
                    var w = new RodaFolderWindow();
                    if (owner != null && owner.IsVisible) w.Owner = owner;
                    if (w.ShowDialog() != true) return false;
                    RodaFolder.Choose(w.Folder);
                    ShellLogger.Info($"Roda folder: chosen {w.Folder} at the first put");
                    return true;
            }
        }
    }

    internal sealed class RodaFolderWindow : Window
    {
        private readonly TextBlock _path = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        private readonly TextBlock _problem = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
        private readonly Button _use = new Button { Content = L("Use this folder"), IsDefault = true, MinWidth = 80, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };

        public string Folder { get; private set; } = RodaFolder.Root;

        public RodaFolderWindow()
        {
            DialogRows.Dialog(this, L("Roda's folder"));
            var panel = new StackPanel { Margin = new Thickness(14), MinWidth = 420 };
            panel.Children.Add(new TextBlock { Text = L("Where should Roda keep its things?"), FontWeight = FontWeights.SemiBold });
            panel.Children.Add(DialogRows.Hint(L("Machines, QEMU, Android apps and Spokes go in one folder. You can copy it by hand, and change it later in Settings.")));
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            row.Children.Add(_path);
            var other = new Button { Content = L("Choose another folder..."), Padding = new Thickness(10, 2, 10, 2) };
            other.Click += (s, e) => Pick();
            row.Children.Add(other);
            panel.Children.Add(row);
            panel.Children.Add(_problem);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            _use.Click += (s, e) => DialogResult = true;
            buttons.Children.Add(_use);
            buttons.Children.Add(new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80, Padding = new Thickness(10, 2, 10, 2) });
            panel.Children.Add(buttons);
            ButtonLook.Use(this);
            Content = panel;
            Show(Folder, null);
        }

        private void Pick()
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = L("Roda's folder") };
            if (dlg.ShowDialog(this) != true) return;
            string to = RodaFolderMove.Target(dlg.FolderName);
            var problem = string.Equals(to, RodaFolder.Root, StringComparison.OrdinalIgnoreCase) ? null : RodaFolderMove.Check(RodaFolder.Root, to, null);
            Show(to, problem);
        }

        private void Show(string folder, MoveProblem problem)
        {
            _path.Text = folder;
            if (problem == null) Folder = folder;
            _problem.Text = problem == null ? "" : L(problem.Text, problem.Args);
            _problem.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
            _use.IsEnabled = problem == null;
        }
    }
}
#endif
