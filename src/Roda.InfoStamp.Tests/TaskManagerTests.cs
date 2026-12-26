using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    /// <summary>Cards 3960A-3968A: the task manager's readings, its tree, and ending a task.</summary>
    public class TaskManagerTests
    {
        private static RunningTask T(int pid, int parent, string name, double cpu = 0, ulong memory = 0, int minutesAgo = 10, int session = 1) =>
            new RunningTask { Pid = pid, ParentPid = parent, Name = name, CpuShare = cpu, PrivateBytes = memory, SessionId = session, Started = new DateTime(2026, 12, 21, 12, 0, 0).AddMinutes(-minutesAgo) };

        [Fact]
        public void The_reading_finds_this_program_with_its_start_time_and_the_tasks_it_started()
        {
            using Process child = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            try
            {
                var tasks = TaskList.Take();
                var self = tasks.Single(t => t.Pid == Environment.ProcessId);
                Assert.True(Math.Abs((self.Started.Value - Process.GetCurrentProcess().StartTime).TotalSeconds) < 2);
                Assert.True(self.PrivateBytes > 0);
                Assert.Equal(Environment.ProcessId, tasks.Single(t => t.Pid == child.Id).ParentPid);
            }
            finally { child.Kill(); }
        }

        [Fact]
        public void Tasks_of_one_program_count_together_and_the_busiest_comes_first()
        {
            var tasks = new[] { T(10, 1, "chrome", 0.10, 300), T(11, 1, "Chrome", 0.15, 200), T(20, 1, "code", 0.20, 900), T(30, 1, "idle", 0, 100) };
            tasks[2].DiskBytesPerSecond = 5;
            tasks[3].DiskBytesPerSecond = 7;

            var byCpu = TaskTree.Busiest(tasks, TaskColumn.Cpu, 2);
            Assert.Equal(new[] { "chrome", "code" }, byCpu.Select(p => p.Task.Name));
            Assert.Equal(0.25, byCpu[0].Cpu, 3);
            Assert.Equal(500UL, byCpu[0].Memory);
            Assert.Equal("code", TaskTree.Busiest(tasks, TaskColumn.Memory, 1)[0].Task.Name);
            Assert.Equal(new[] { "idle", "code" }, TaskTree.Busiest(tasks, TaskColumn.Disk, 2).Select(p => p.Task.Name));
        }

        [Fact]
        public void A_task_is_found_and_counted_by_what_its_program_calls_itself()
        {
            var tasks = new[] { T(10, 1, "chrome", 0.1), T(11, 1, "code", 0.2) };
            tasks[0].Title = "Google Chrome";
            Assert.Equal(10, TaskTree.Build(tasks, true, TaskColumn.Name, false, "google", null).Single().Task.Pid);
            Assert.Equal(10, TaskTree.Build(tasks, true, TaskColumn.Name, false, "chrome", null).Single().Task.Pid);
            Assert.Equal(new[] { "code", "Google Chrome" }, TaskTree.Build(tasks, false, TaskColumn.Name, false, null, null).Select(r => r.Task.Title));
        }

        [Fact]
        public void The_file_tells_whose_task_it_is()
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows), programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string Of(string file) => TaskFiles.GroupOf(file, new[] { @"Q:\Roda" });
            Assert.Equal(TaskGroup.Roda, Of(@"Q:\Roda\Spokes\Vigil\vigil.exe"));
            Assert.Equal(TaskGroup.Yours, Of(@"Q:\Roda games\game.exe"));
            Assert.Equal(TaskGroup.Yours, Of(programs + @"\Google\Chrome\chrome.exe"));
            Assert.Equal(TaskGroup.Windows, Of(programs + @"\Windows Defender\MsMpEng.exe"));

            Assert.Equal(TaskGroup.Yours, Of(windows + @"\Temp\setup\setup.exe"));

            // a protected task too, without administrator rights
            string protectedTask = TaskFiles.Of(TaskList.Take().First(t => t.Name == "csrss").Pid);
            Assert.Equal(windows + @"\system32\csrss.exe", protectedTask, ignoreCase: true);
            Assert.Equal(TaskGroup.Windows, Of(protectedTask));
            Assert.Equal(TaskGroup.Windows, Of(TaskFiles.Of(4)));   // the kernel has no file
        }

        [Fact]
        public void User_and_publisher_are_read_where_windows_allows_it_and_the_empty_ones_sort_last()
        {
            Assert.Equal(Environment.UserName, TaskFiles.UserOf(Environment.ProcessId), ignoreCase: true);
            var all = TaskList.Take();
            foreach (RunningTask t in all) t.User = TaskFiles.UserOf(t.Pid);   // other users' and protected tasks: empty, never an error
            Assert.Contains(all, t => t.User == null);

            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Assert.Equal("Microsoft Corporation", TaskFiles.PublisherOf(windows + @"\explorer.exe"));
            Assert.Null(TaskFiles.PublisherOf(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".exe")));

            var tasks = new[] { T(1, 0, "a"), T(2, 0, "b"), T(3, 0, "c") };
            tasks[1].User = "Zoe";
            tasks[2].User = "adam";
            Assert.Equal(new[] { 3, 2, 1 }, TaskTree.Build(tasks, false, TaskColumn.User, false, "", null).Select(r => r.Task.Pid));
        }

        [Fact]
        public void A_program_is_in_one_group_of_ones_own_and_the_groups_survive_saving()
        {
            var groups = new List<OwnTaskGroup>();
            int games = OwnTaskGroups.Add(groups, "Games").Id, work = OwnTaskGroups.Add(groups, " Work\t1 ").Id;
            groups = OwnTaskGroups.Put(groups, "Steam", games);
            groups = OwnTaskGroups.Put(groups, "Google Chrome", games);
            groups = OwnTaskGroups.Put(groups, "google chrome", work);

            groups = OwnTaskGroups.Read(OwnTaskGroups.ToSave(groups));
            Assert.Equal(new[] { "Steam" }, groups[0].Programs);
            Assert.Equal(new[] { "google chrome" }, groups[1].Programs);
            Assert.Equal("Work 1", groups[1].Name);

            groups.RemoveAt(0);
            Assert.Equal(games, OwnTaskGroups.Add(groups, "Music").Id);   // the free number, so the colours stay apart
            Assert.Empty(OwnTaskGroups.Read(new[] { "", "damaged" }));
        }

        [Fact]
        public void A_program_brings_what_runs_from_its_folder_but_not_what_was_put_elsewhere()
        {
            RunningTask Program(string name, string file, string group = TaskGroup.Yours) => new RunningTask { Name = name, File = file, Group = group };
            var tasks = new[]
            {
                Program("Steam", @"Q:\Steam\steam.exe"), Program("Steam helper", @"Q:\Steam\bin\helper.exe"), Program("Music", @"Q:\Steam\music\music.exe"),
                Program("Steamroller", @"Q:\Steamroller\roller.exe"), Program("Notepad", @"Q:\Windows\notepad.exe", TaskGroup.Windows), Program("Service", @"Q:\Windows\service.exe", TaskGroup.Windows),
            };
            OwnTaskGroups.Assign(tasks, new[] { new OwnTaskGroup(0, "Games", new[] { "Steam", "Notepad" }), new OwnTaskGroup(1, "Work", new[] { "Music" }) });
            Assert.Equal(new[] { "own0", "own0", "own1", TaskGroup.Yours, "own0", TaskGroup.Windows }, tasks.Select(t => t.Group));
        }

        [Fact]
        public void The_history_tells_the_same_as_the_row_and_the_group()
        {
            var tasks = new[] { T(10, 1, "Roda", 0.1), T(11, 10, "chrome", 0.2), T(12, 10, "vigil", 0.05) };
            tasks[0].Group = tasks[2].Group = TaskGroup.Roda;
            var history = new TaskHistory(2);
            for (int i = 0; i < 3; i++) history.Add(tasks);

            Assert.Equal(new[] { 0.1, 0.1 }, history.OfTask(tasks[0], false, false).Cpu);
            Assert.Equal(0.35, history.OfTask(tasks[0], true, false).Cpu[1], 3);
            Assert.Equal(0.15, history.OfTask(tasks[0], true, true).Cpu[1], 3);
            Assert.Equal(0.15, history.OfGroup(TaskGroup.Roda).Cpu[1], 3);
            Assert.Equal(0.35, history.OfGroup(null).Cpu[1], 3);

            history.Add(new[] { tasks[0] });
            Assert.Null(history.OfTask(tasks[1], false, false));
        }

        [Fact]
        public void What_a_program_writes_to_a_file_is_counted_as_its_disk_use()
        {
            ulong Mine() => TaskList.Take().Single(t => t.Pid == Environment.ProcessId).IoBytes;
            const int size = 8 << 20;
            string file = System.IO.Path.GetTempFileName();
            try
            {
                ulong before = Mine();
                System.IO.File.WriteAllBytes(file, new byte[size]);
                Assert.InRange(Mine() - before, (ulong)size, 2UL * size);
            }
            finally { System.IO.File.Delete(file); }
        }

        [Fact]
        public void A_tree_is_folded_to_its_roots_with_totals_and_opens_where_it_is_expanded()
        {
            var tasks = new[] { T(10, 1, "chrome", 0.05, 100), T(11, 10, "chrome", 0.10, 200), T(12, 10, "chrome", 0.01, 50), T(20, 1, "code", 0.20, 10) };
            var folded = TaskTree.Build(tasks, true, TaskColumn.Cpu, true, "", new HashSet<string>());
            Assert.Equal(new[] { 20, 10 }, folded.Select(r => r.Task.Pid));   // pid 1 is not running: both are roots; code 0.20 beats chrome's total 0.16
            Assert.Equal(0.16, folded[1].Cpu, 3);
            Assert.Equal(350UL, folded[1].Memory);
            Assert.Equal(2, folded[1].Below);

            var open = TaskTree.Build(tasks, true, TaskColumn.Cpu, true, "", new HashSet<string> { TaskTree.KeyOf(tasks[0]) });
            Assert.Equal(new[] { 20, 10, 11, 12 }, open.Select(r => r.Task.Pid));
            Assert.Equal(new[] { 0, 0, 1, 1 }, open.Select(r => r.Depth));
        }

        [Fact]
        public void A_number_that_was_reused_does_not_make_the_old_parent_a_parent()
        {
            // pid 10 started after pid 11, so 11's "parent 10" was another program that has since ended
            var tasks = new[] { T(10, 1, "new", minutesAgo: 1), T(11, 10, "old", minutesAgo: 30) };
            var rows = TaskTree.Build(tasks, true, TaskColumn.Name, false, "", new HashSet<string>());
            Assert.Equal(2, rows.Count);
            Assert.All(rows, r => Assert.Equal(0, r.Depth));
        }

        [Fact]
        public void Sorting_by_running_time_and_by_start_time_are_opposites_and_search_gives_a_flat_list()
        {
            var tasks = new[] { T(1, 0, "old", minutesAgo: 90), T(2, 0, "mid", minutesAgo: 30), T(3, 0, "new", minutesAgo: 2) };
            Assert.Equal(new[] { 1, 2, 3 }, TaskTree.Build(tasks, false, TaskColumn.Started, false, "", null).Select(r => r.Task.Pid));
            Assert.Equal(new[] { 1, 2, 3 }, TaskTree.Build(tasks, false, TaskColumn.RunningFor, true, "", null).Select(r => r.Task.Pid));
            Assert.Equal(new[] { 2 }, TaskTree.Build(tasks, true, TaskColumn.Name, false, "mi", null).Select(r => r.Task.Pid));
            Assert.Equal(new[] { 3 }, TaskTree.Build(tasks, true, TaskColumn.Name, false, "3", null).Select(r => r.Task.Pid));
        }

        [Fact]
        public void Core_windows_tasks_cannot_be_ended_and_roda_and_services_are_asked_first()
        {
            Assert.Equal(EndRisk.Core, TaskActions.Classify(T(700, 4, "csrss", session: 0), 5000));
            Assert.Equal(EndRisk.Core, TaskActions.Classify(T(4, 0, "System", session: 0), 5000));
            Assert.Equal(EndRisk.Roda, TaskActions.Classify(T(5000, 4, "Roda"), 5000));
            Assert.Equal(EndRisk.System, TaskActions.Classify(T(900, 700, "spooler", session: 0), 5000));
            Assert.Equal(EndRisk.Normal, TaskActions.Classify(T(900, 700, "notepad"), 5000));
            Assert.Equal(EndRisk.Roda, TaskActions.Classify(new[] { T(900, 700, "notepad"), T(5000, 4, "Roda") }, 5000));
        }

        [Fact]
        public void Ending_by_force_stops_the_task_and_its_tree_and_never_a_task_that_has_the_number_now()
        {
            using Process parent = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 60 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false });
            using Process loner = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            try
            {
                RunningTask kids = null;
                for (int i = 0; i < 50 && kids == null; i++)
                {
                    System.Threading.Thread.Sleep(100);
                    kids = TaskList.Take().FirstOrDefault(t => t.ParentPid == parent.Id);
                }
                Assert.NotNull(kids);
                var all = TaskList.Take();
                RunningTask lonerTask = all.Single(t => t.Pid == loner.Id);

                // gentle end has nothing to ask: a console program has no window
                Assert.False(TaskActions.EndGently(lonerTask));
                Assert.False(loner.HasExited);

                // the same number with another start time is another program: nothing happens
                var impostor = new RunningTask { Pid = loner.Id, Started = lonerTask.Started.Value.AddHours(-5) };
                Assert.Equal(EndResult.Replaced, TaskActions.EndNow(impostor, false));
                Assert.False(loner.HasExited);

                Assert.Equal(EndResult.Ended, TaskActions.EndNow(lonerTask, false));
                Assert.True(loner.WaitForExit(5000));

                RunningTask parentTask = all.Single(t => t.Pid == parent.Id);
                Assert.Equal(EndResult.Ended, TaskActions.EndNow(parentTask, true));
                Assert.True(parent.WaitForExit(5000));
                Assert.True(Process.GetProcesses().All(p => p.Id != kids.Pid) || WaitGone(kids.Pid));
                Assert.Equal(EndResult.Gone, TaskActions.EndNow(lonerTask, false));
            }
            finally
            {
                if (!loner.HasExited) loner.Kill();
                if (!parent.HasExited) parent.Kill(true);
            }
        }

        private static bool WaitGone(int pid)
        {
            for (int i = 0; i < 30; i++)
            {
                if (Process.GetProcesses().All(p => p.Id != pid)) return true;
                System.Threading.Thread.Sleep(100);
            }
            return false;
        }

        [Theory]
        [InlineData("notepad", "notepad", "")]
        [InlineData("  notepad  C:\\a b.txt ", "notepad", "C:\\a b.txt")]
        [InlineData("\"C:\\Program Files\\x\\y.exe\" /s", "C:\\Program Files\\x\\y.exe", "/s")]
        [InlineData("", "", "")]
        public void Run_new_task_splits_the_program_from_its_arguments(string text, string program, string arguments)
        {
            Assert.Equal((program, arguments), TaskActions.SplitCommand(text));
        }
    }
}
