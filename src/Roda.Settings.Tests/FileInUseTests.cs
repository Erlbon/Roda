// Licensed under the Apache License 2.0, like the rest of this tree. "This file is in use" on the desktop (918).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Roda.Common;
using Roda.InfoStamp;
using Xunit;

namespace Roda.Settings.Tests
{
    public class FileInUseTests
    {
        [Fact]
        public void Only_the_held_files_wait_and_Roda_services_and_Explorer_are_not_offered_for_ending()
        {
            string folder = Directory.CreateTempSubdirectory("roda-in-use-").FullName;
            string held = Path.Combine(folder, "held.txt"), free = Path.Combine(folder, "free.txt");
            File.WriteAllText(free, "x");
            using (new FileStream(held, FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
            {
                Assert.Equal(new[] { held }, FileInUse.Held(new[] { free, held }, folder));
                List<FileHolder> holders = FileHolders.Of(new[] { held });
                Assert.Equal(EndRisk.Roda, Assert.Single(holders).Risk);   // this program holds it, as Roda would
                holders.Add(new FileHolder(new RunningTask { Pid = 1 }, EndRisk.System, false));
                holders.Add(new FileHolder(new RunningTask { Pid = 2 }, EndRisk.Normal, true));
                OnWindowThread(() => Assert.Empty(EndButtons(new FileInUseList(new[] { held }, folder, Task.FromResult(holders)))));
            }
            Directory.Delete(folder, true);
        }

        [Fact]
        public void A_file_dropped_on_the_folder_it_lies_in_goes_nowhere() =>
            Assert.Equal(new[] { @"C:\Other\b.txt" }, FileInUse.Leaving(new[] { @"C:\Desk\a.txt", @"C:\Other\b.txt" }, @"C:\Desk"));

        [Fact]
        public void A_move_to_another_drive_deletes_the_file_where_it_was()
        {
            Assert.True(FileInUse.IsOnAnotherDrive(@"C:\Desk\tool.exe", @"D:\Tools"));
            Assert.False(FileInUse.IsOnAnotherDrive(@"C:\Desk\tool.exe", @"c:\Tools"));
        }

        [Fact]
        public void The_first_press_only_asks_and_a_double_click_does_not_end_by_force()
        {
            using Process program = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            try
            {
                RunningTask task = TaskList.Take().Single(t => t.Pid == program.Id);
                var holders = new List<FileHolder> { new FileHolder(task, EndRisk.Normal, false) };
                OnWindowThread(() =>
                {
                    var list = new FileInUseList(new[] { "x.txt" }, null, Task.FromResult(holders));
                    _ = new Window { Content = list };   // never shown
                    Button end = Assert.Single(EndButtons(list));
                    Assert.True(end.IsEnabled);
                    end.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Assert.False(Assert.Single(EndButtons(list)).IsEnabled);
                });
                Assert.False(program.HasExited);
            }
            finally
            {
                program.Kill();
            }
        }

        private static List<Button> EndButtons(FileInUseList list) =>
            ((StackPanel)((ScrollViewer)list.Content).Content).Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<Button>()).ToList();

        private static void OnWindowThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the window test hung");
            Assert.Null(failed);
        }
    }
}
