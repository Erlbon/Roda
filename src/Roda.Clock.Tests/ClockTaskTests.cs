using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    // 9 Dec 2026 (2549B, 2550A, 2551A, 2552B): the status panel's task list: the lines of tasks.md, the order, the due
    // labels, the day typed at the end of a task, the day's one alert and the search box's "task ...".
    public class ClockTaskTests
    {
        private static readonly DateTime Today = new DateTime(2026, 12, 9);   // a Wednesday, the mockup's day

        private const string MockupFile =
            "- [ ] Call the chimney sweep  due:2026-12-07\n" +
            "- [ ] Back up the laptop  due:2026-12-09\n" +
            "- [ ] Renew the car insurance  due:2026-12-11\n" +
            "- [ ] Order printer ink\n" +
            "- [x] Book the ferry tickets  done:2026-12-08\n";

        // ---- the lines ----

        [Fact]
        public void Reads_the_mockups_file()
        {
            var tasks = TaskList.Parse(MockupFile).Tasks;
            Assert.Equal(5, tasks.Count);
            Assert.Equal("Call the chimney sweep", tasks[0].Text);
            Assert.Equal(new DateTime(2026, 12, 7), tasks[0].Due);
            Assert.False(tasks[0].Done);
            Assert.Null(tasks[3].Due);
            Assert.True(tasks[4].Done);
            Assert.Equal(new DateTime(2026, 12, 8), tasks[4].DoneOn);
            Assert.Equal("Book the ferry tickets", tasks[4].Text);
        }

        [Fact]
        public void An_untouched_file_is_written_back_byte_for_byte()
        {
            string text = "# Tasks\r\n\r\nSome note.\r\n* [X]   Odd   spacing due:2026-12-11   \r\n  - [ ] Indented\r\n- not a task\r\n- [ ]\r\nlast line without a newline";
            Assert.Equal(text, TaskList.Parse(text).ToText());
            Assert.Equal(MockupFile, TaskList.Parse(MockupFile).ToText());
            Assert.Equal("", TaskList.Parse("").ToText());
            Assert.Equal("", TaskList.Parse(null).ToText());
        }

        [Fact]
        public void Other_bullets_a_capital_X_and_an_indent_are_tasks_too()
        {
            var tasks = TaskList.Parse("* [X]   Odd   spacing due:2026-12-11   \n  + [ ] Indented\n- [ ]\n-[ ] no space\n").Tasks;
            Assert.Equal(2, tasks.Count);
            Assert.Equal("Odd spacing", tasks[0].Text);
            Assert.True(tasks[0].Done);
            Assert.Equal(new DateTime(2026, 12, 11), tasks[0].Due);
            Assert.Equal("Indented", tasks[1].Text);
        }

        [Fact]
        public void A_date_that_is_no_date_stays_in_the_words()
        {
            ClockTask t = TaskList.ParseLine("- [ ] Fix due:2026-13-45 and overdue:2026-12-01");
            Assert.Equal("Fix due:2026-13-45 and overdue:2026-12-01", t.Text);
            Assert.Null(t.Due);
        }

        [Fact]
        public void A_changed_task_is_written_as_a_fresh_line_and_the_rest_is_kept()
        {
            TaskList list = TaskList.Parse("# Home\n* [ ]   Odd   spacing\n\n- [ ] Other\nnote\n");
            Assert.True(list.SetDone(list.Tasks[0], true, Today));
            Assert.Equal("# Home\n- [x] Odd spacing  done:2026-12-09\n\n- [ ] Other\nnote\n", list.ToText());
            Assert.True(list.SetDone(list.Tasks[0], false, Today));
            Assert.Equal("# Home\n- [ ] Odd spacing\n\n- [ ] Other\nnote\n", list.ToText());
        }

        [Fact]
        public void Ticking_keeps_the_due_day_so_unticking_brings_it_back()
        {
            TaskList list = TaskList.Parse("- [ ] Pay  due:2026-12-11\n");
            list.SetDone(list.Tasks[0], true, Today);
            Assert.Equal("- [x] Pay  due:2026-12-11  done:2026-12-09\n", list.ToText());
            TaskList again = TaskList.Parse(list.ToText());
            again.SetDone(again.Tasks[0], false, Today);
            Assert.Equal("- [ ] Pay  due:2026-12-11\n", again.ToText());
        }

        [Fact]
        public void A_new_task_goes_after_the_last_open_one()
        {
            TaskList list = TaskList.Parse(MockupFile);
            list.Add("Renew the passport", new DateTime(2026, 12, 11));
            string[] lines = list.ToText().Split('\n');
            Assert.Equal("- [ ] Renew the passport  due:2026-12-11", lines[4]);
            Assert.Equal("- [x] Book the ferry tickets  done:2026-12-08", lines[5]);

            TaskList onlyDone = TaskList.Parse("# T\n- [x] Old\n");
            onlyDone.Add("New", null);
            Assert.Equal("# T\n- [ ] New\n- [x] Old\n", onlyDone.ToText());

            TaskList empty = TaskList.Parse("");
            empty.Add("  First   task ", null);
            Assert.Equal("- [ ] First task" + Environment.NewLine, empty.ToText());
            Assert.Null(empty.Add("   ", null));
        }

        [Fact]
        public void A_file_without_a_last_newline_gets_none_added_between_but_keeps_its_end()
        {
            TaskList list = TaskList.Parse("- [ ] One");
            list.Add("Two", null);
            Assert.Equal("- [ ] One" + Environment.NewLine + "- [ ] Two", list.ToText());
        }

        [Fact]
        public void Edit_changes_words_and_day_and_remove_takes_the_line_out()
        {
            TaskList list = TaskList.Parse(MockupFile);
            ClockTask ink = list.Tasks[3];
            Assert.True(list.Edit(ink, "Order printer ink and paper", new DateTime(2026, 12, 12)));
            Assert.Contains("- [ ] Order printer ink and paper  due:2026-12-12\n", list.ToText());
            Assert.False(list.Edit(ink, "Order printer ink and paper", new DateTime(2026, 12, 12)));   // nothing new
            Assert.False(list.Edit(ink, "  ", null));
            Assert.True(list.Remove(ink));
            Assert.DoesNotContain("printer", list.ToText());
            Assert.False(list.Remove(ink));
        }

        [Fact]
        public void A_task_from_before_the_file_was_read_again_is_found_by_what_it_says()
        {
            ClockTask old = TaskList.Parse(MockupFile).Tasks[1];
            TaskList fresh = TaskList.Parse("# moved\n" + MockupFile);
            Assert.True(fresh.SetDone(old, true, Today));
            Assert.True(fresh.Tasks[1].Done);
            Assert.Null(fresh.Find(new ClockTask()));
        }

        // ---- the order and the labels ----

        [Fact]
        public void Order_is_late_today_dated_undated_done()
        {
            TaskList list = TaskList.Parse(
                "- [x] Done long ago  done:2026-11-01\n" +
                "- [ ] Undated one\n" +
                "- [ ] Next week  due:2026-12-16\n" +
                "- [ ] Today  due:2026-12-09\n" +
                "- [ ] One day late  due:2026-12-08\n" +
                "- [x] Done yesterday  done:2026-12-08\n" +
                "- [ ] Friday  due:2026-12-11\n" +
                "- [ ] A week late  due:2026-12-02\n" +
                "- [ ] Undated two\n");
            Assert.Equal(new[]
            {
                "A week late", "One day late", "Today", "Friday", "Next week", "Undated one", "Undated two", "Done yesterday", "Done long ago"
            }, list.Ordered(Today).Select(t => t.Text).ToArray());
        }

        [Fact]
        public void Due_labels_are_the_mockups()
        {
            var tasks = TaskList.Parse(MockupFile).Tasks;
            Assert.Equal("2 days late", ClockTasks.DueLabel(tasks[0], Today));
            Assert.Equal("today", ClockTasks.DueLabel(tasks[1], Today));
            Assert.Equal("Fri 11 Dec", ClockTasks.DueLabel(tasks[2], Today));
            Assert.Equal("", ClockTasks.DueLabel(tasks[3], Today));
            Assert.Equal("", ClockTasks.DueLabel(tasks[4], Today));
            Assert.Equal("1 day late", ClockTasks.DueLabel(TaskList.ParseLine("- [ ] x  due:2026-12-08"), Today));
            Assert.Equal("Tue 5 Jan 2027", ClockTasks.DueLabel(TaskList.ParseLine("- [ ] x  due:2027-01-05"), Today));
            // the time of day never matters
            Assert.Equal("today", ClockTasks.DueLabel(tasks[1], Today.AddHours(23.9)));
            Assert.Equal(TaskDue.Done, ClockTasks.State(TaskList.ParseLine("- [x] x  due:2026-12-01"), Today));
        }

        [Fact]
        public void A_done_task_shows_the_day_it_was_done()
        {
            Assert.Equal("done Tue 8 Dec", ClockTasks.DoneLabel(TaskList.ParseLine("- [x] x  done:2026-12-08"), Today));
            Assert.Equal("done Mon 30 Nov", ClockTasks.DoneLabel(TaskList.ParseLine("- [x] x  done:2026-11-30"), Today));
            Assert.Equal("done Fri 5 Dec 2025", ClockTasks.DoneLabel(TaskList.ParseLine("- [x] x  done:2025-12-05"), Today));
            Assert.Equal("", ClockTasks.DoneLabel(TaskList.ParseLine("- [x] x"), Today));
            Assert.Equal("", ClockTasks.DoneLabel(TaskList.ParseLine("- [ ] x  due:2026-12-08"), Today));
        }

        // ---- the day typed at the end ----

        [Theory]
        [InlineData("today", "2026-12-09")]
        [InlineData("Tomorrow", "2026-12-10")]
        [InlineData("fri", "2026-12-11")]
        [InlineData("Friday", "2026-12-11")]
        [InlineData("thu", "2026-12-10")]
        [InlineData("wed", "2026-12-16")]      // today's own weekday is next week's: "today" says today
        [InlineData("tue", "2026-12-15")]
        [InlineData("sun", "2026-12-13")]
        [InlineData("12.12", "2026-12-12")]
        [InlineData("12.12.", "2026-12-12")]
        [InlineData("9.12", "2026-12-09")]
        [InlineData("8.12", "2027-12-08")]     // passed this year: the next one ahead
        [InlineData("1.3", "2027-03-01")]
        [InlineData("24/12", "2026-12-24")]
        [InlineData("5.1.27", "2027-01-05")]
        [InlineData("5.1.2028", "2028-01-05")]
        [InlineData("2026-12-11", "2026-12-11")]
        [InlineData("due:2026-12-11", "2026-12-11")]
        public void Reads_a_due_day(string word, string expected)
        {
            Assert.True(ClockTasks.TryDay(word, Today, out DateTime day));
            Assert.Equal(expected, day.ToString("yyyy-MM-dd"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("ink")]
        [InlineData("31.2")]
        [InlineData("0.5")]
        [InlineData("12.13")]
        [InlineData("2026-02-30")]
        [InlineData("12")]
        [InlineData("fr")]
        [InlineData("3-4")]
        public void Other_words_are_not_days(string word)
        {
            Assert.False(ClockTasks.TryDay(word, Today, out _));
        }

        [Fact]
        public void The_day_is_split_off_the_end_of_what_was_typed()
        {
            ClockTasks.SplitDue("Renew the passport fri", Today, out string text, out DateTime? due);
            Assert.Equal("Renew the passport", text);
            Assert.Equal(new DateTime(2026, 12, 11), due);

            ClockTasks.SplitDue("  Order   printer ink  ", Today, out text, out due);
            Assert.Equal("Order printer ink", text);
            Assert.Null(due);

            // a day alone, or in the middle, is part of the words
            ClockTasks.SplitDue("Friday", Today, out text, out due);
            Assert.Equal("Friday", text);
            Assert.Null(due);
            ClockTasks.SplitDue("Ask about friday shifts", Today, out text, out due);
            Assert.Equal("Ask about friday shifts", text);
            Assert.Null(due);

            ClockTasks.SplitDue("", Today, out text, out due);
            Assert.Equal("", text);
            ClockTasks.SplitDue(null, Today, out text, out due);
            Assert.Equal("", text);
        }

        [Fact]
        public void The_line_to_edit_reads_back_as_the_same_task()
        {
            foreach (ClockTask task in TaskList.Parse(MockupFile).Tasks)
            {
                ClockTasks.SplitDue(ClockTasks.EditText(task), Today, out string text, out DateTime? due);
                Assert.Equal(task.Text, text);
                Assert.Equal(task.Due, due);
            }
            Assert.Equal("Call the chimney sweep 7.12.2026", ClockTasks.EditText(TaskList.Parse(MockupFile).Tasks[0]));
        }

        [Fact]
        public void The_small_line_says_what_Enter_will_do()
        {
            Assert.Equal("Enter adds it, due Fri 11 Dec · Esc leaves", ClockTasks.TypingHint("Renew the passport fri", Today, editing: false));
            Assert.Equal("Enter adds it, due today · Esc leaves", ClockTasks.TypingHint("Back up today", Today, editing: false));
            Assert.Equal("Enter adds it · Esc leaves", ClockTasks.TypingHint("Order printer ink", Today, editing: false));
            Assert.Equal("Enter saves it, due Fri 11 Dec · Esc leaves", ClockTasks.TypingHint("Renew the passport 11.12.2026", Today, editing: true));
            Assert.Equal("Enter saves it · Esc leaves", ClockTasks.TypingHint("Order printer ink", Today, editing: true));
            Assert.Equal("Enter removes it · Esc leaves", ClockTasks.TypingHint("  ", Today, editing: true));
            Assert.Contains("Esc leaves", ClockTasks.TypingHint("", Today, editing: false));
        }

        // ---- the month view's marks and the day's alert ----

        [Fact]
        public void A_day_names_its_open_tasks_only()
        {
            var tasks = TaskList.Parse(MockupFile + "- [x] Done on the 11th  due:2026-12-11  done:2026-12-09\n").Tasks;
            Assert.Equal(new[] { "Renew the car insurance" }, ClockTasks.DueOn(tasks, new DateTime(2026, 12, 11)).ToArray());
            Assert.Empty(ClockTasks.DueOn(tasks, new DateTime(2026, 12, 12)));
            Assert.Empty(ClockTasks.DueOn(tasks, new DateTime(2026, 12, 8)));   // done is not due
        }

        [Fact]
        public void The_days_alert_is_the_mockups()
        {
            var alert = ClockTasks.DayAlert(TaskList.Parse(MockupFile).Tasks, Today);
            Assert.NotNull(alert);
            Assert.Equal("1 due today, 1 late", alert.Value.Title);
            Assert.Equal("Back up the laptop · Call the chimney sweep (2 days late)", alert.Value.Message);
        }

        [Fact]
        public void The_days_alert_with_only_one_kind_and_with_nothing()
        {
            Assert.Null(ClockTasks.DayAlert(TaskList.Parse("- [ ] Later  due:2026-12-11\n- [ ] Undated\n- [x] Old  due:2026-12-01\n").Tasks, Today));
            Assert.Equal("2 due today", ClockTasks.DayAlert(TaskList.Parse("- [ ] A  due:2026-12-09\n- [ ] B  due:2026-12-09\n").Tasks, Today).Value.Title);
            Assert.Equal("1 task late", ClockTasks.DayAlert(TaskList.Parse("- [ ] A  due:2026-12-08\n").Tasks, Today).Value.Title);
            var two = ClockTasks.DayAlert(TaskList.Parse("- [ ] A  due:2026-12-08\n- [ ] B  due:2026-12-01\n").Tasks, Today).Value;
            Assert.Equal("2 tasks late", two.Title);
            Assert.Equal("B (8 days late) · A (1 day late)", two.Message);   // the longest late first
            Assert.Equal("2026-12-09", ClockTasks.DayKey(Today.AddHours(8)));
        }

        // ---- the search box ----

        [Fact]
        public void The_search_box_reads_task()
        {
            ClockRequest r = ClockRequests.Parse("task order printer ink fri", Today.AddHours(14));
            Assert.Equal(ClockRequestKind.Task, r.Kind);
            Assert.Equal("order printer ink", r.TaskText);
            Assert.Equal(new DateTime(2026, 12, 11), r.Due);
            Assert.Equal("Add the task: order printer ink (due Fri 11 Dec)", r.Text);

            r = ClockRequests.Parse("Task Call the plumber", Today);
            Assert.Equal("Call the plumber", r.TaskText);
            Assert.Null(r.Due);
            Assert.Equal("Add the task: Call the plumber", r.Text);

            Assert.Equal("Add the task: Back up (due today)", ClockRequests.Parse("task Back up today", Today).Text);
            Assert.Null(ClockRequests.Parse("task", Today));
            Assert.Null(ClockRequests.Parse("task   ", Today));
            Assert.Null(ClockRequests.Parse("taskbar settings", Today));
            Assert.Equal(ClockRequestKind.Timer, ClockRequests.Parse("timer 25", Today).Kind);   // the others still work
        }

        [Fact]
        public void Commands_typed_in_the_search_box_work_with_or_without_a_leading_space()
        {
            // 2882B (13 Dec 2026): plain-word commands work directly without a leading space; leading space is still
            // accepted, and Windows system names ("task manager", "task scheduler", "task view") stay plain searches.
            Assert.Equal(ClockRequestKind.Task, ClockRequests.ParseTyped(" task buy milk", Today).Kind);
            Assert.Equal(ClockRequestKind.Timer, ClockRequests.ParseTyped(" timer 25", Today).Kind);
            Assert.Equal(ClockRequestKind.Stopwatch, ClockRequests.ParseTyped(" stopwatch", Today).Kind);
            Assert.Equal(ClockRequestKind.Until, ClockRequests.ParseTyped(" until 24.12", Today).Kind);
            Assert.Equal(ClockRequestKind.OldStyle, ClockRequests.ParseTyped(" 25.10.1917 os", Today).Kind);

            Assert.Equal(ClockRequestKind.Task, ClockRequests.ParseTyped("task buy milk", Today).Kind);
            Assert.Equal(ClockRequestKind.Timer, ClockRequests.ParseTyped("timer 25", Today).Kind);
            Assert.Equal(ClockRequestKind.Stopwatch, ClockRequests.ParseTyped("stopwatch", Today).Kind);
            Assert.Equal(ClockRequestKind.Until, ClockRequests.ParseTyped("until 24.12", Today).Kind);
            Assert.Equal(ClockRequestKind.OldStyle, ClockRequests.ParseTyped("25.10.1917 os", Today).Kind);

            Assert.Null(ClockRequests.ParseTyped("task manager", Today));
            Assert.Null(ClockRequests.ParseTyped("task scheduler", Today));
            Assert.Null(ClockRequests.ParseTyped("task view", Today));
            Assert.Equal(ClockRequestKind.Task, ClockRequests.ParseTyped(" task manager", Today).Kind);

            Assert.Null(ClockRequests.ParseTyped("", Today));
            Assert.Null(ClockRequests.ParseTyped(null, Today));
            Assert.Null(ClockRequests.ParseTyped("   ", Today));
            Assert.Null(ClockRequests.ParseTyped(" taskbar settings", Today));   // a space and no known verb: a search
        }

        // ---- the file ----

        private sealed class TempFolder : IDisposable
        {
            public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-task-tests-" + Guid.NewGuid().ToString("N"));
            public TempFolder() => Directory.CreateDirectory(Path);
            public string File(string name) => System.IO.Path.Combine(Path, name);
            public void Dispose()
            {
                try { Directory.Delete(Path, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        [Fact]
        public void The_store_makes_the_file_with_the_first_task_and_writes_every_change()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            using var store = new TaskStore();
            int changes = 0;
            store.Changed += (s, e) => changes++;
            store.Open(file);
            Assert.True(store.IsOpen);
            Assert.Empty(store.List.Tasks);
            Assert.False(File.Exists(file));   // nothing is written until there is something to write

            store.Add("Order printer ink", null);
            ClockTask ink = store.List.Tasks[0];
            Assert.Equal("- [ ] Order printer ink" + Environment.NewLine, File.ReadAllText(file));
            store.Add("Renew the passport", new DateTime(2026, 12, 11));
            store.SetDone(ink, true, Today);
            Assert.Equal(
                "- [x] Order printer ink  done:2026-12-09" + Environment.NewLine + "- [ ] Renew the passport  due:2026-12-11" + Environment.NewLine,
                File.ReadAllText(file));
            store.Edit(store.List.Tasks[1], "Renew the passport", null);
            store.Remove(ink);
            Assert.Equal("- [ ] Renew the passport" + Environment.NewLine, File.ReadAllText(file));
            Assert.Equal(6, changes);   // the opening and five changes
            Assert.Null(store.Problem);
        }

        [Fact]
        public void The_store_makes_a_folder_that_is_not_there()
        {
            using var folder = new TempFolder();
            string file = Path.Combine(folder.Path, "notes", "deep", "tasks.md");
            using var store = new TaskStore();
            store.Open(file);
            store.Add("One", null);
            Assert.True(File.Exists(file));
            Assert.Null(store.Problem);
        }

        [Fact]
        public void A_file_that_cannot_be_written_is_reported_as_a_problem()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            Directory.CreateDirectory(file);   // a folder where the file should be: the move over it fails
            using var store = new TaskStore();
            store.Open(file);
            store.Add("One", null);
            Assert.NotNull(store.Problem);
        }

        [Fact]
        public void A_change_made_here_starts_from_what_is_on_disk_now()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n");
            using var store = new TaskStore { QuietMs = 60000 };   // the watcher never gets to read in this test
            store.Open(file);
            ClockTask one = store.List.Tasks[0];
            File.WriteAllText(file, "# Mine\n- [ ] Typed in an editor\n- [ ] One\n");
            store.SetDone(one, true, Today);
            Assert.Equal("# Mine\n- [ ] Typed in an editor\n- [x] One  done:2026-12-09\n", File.ReadAllText(file));
        }

        [Fact]
        public void The_store_reads_the_file_again_when_it_changes_and_not_for_its_own_writes()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n");
            using var store = new TaskStore { QuietMs = 100 };
            store.Open(file);
            Assert.Single(store.List.Tasks);

            int changes = 0;
            using var changed = new AutoResetEvent(false);
            store.Changed += (s, e) => { Interlocked.Increment(ref changes); changed.Set(); };

            // an editor saving in two steps: read once, when it is over
            File.WriteAllText(file, "- [ ] One\n- [ ] Tw");
            File.WriteAllText(file, "- [ ] One\n- [ ] Two  due:2026-12-11\n");
            Assert.True(changed.WaitOne(5000), "the change on disk was not noticed");
            Assert.Equal(2, store.List.Tasks.Count);
            Assert.Equal(new DateTime(2026, 12, 11), store.List.Tasks[1].Due);
            Thread.Sleep(400);
            Assert.Equal(1, changes);

            // our own write comes back from the watcher and changes nothing more
            store.Add("Three", null);
            Assert.Equal(2, changes);
            Thread.Sleep(500);
            Assert.Equal(2, changes);

            // the file is deleted: the list is empty
            changed.Reset();   // the Add above set it
            File.Delete(file);
            Assert.True(changed.WaitOne(5000), "the deletion was not noticed");
            Assert.Empty(store.List.Tasks);
        }

        [Fact]
        public void A_change_on_disk_is_read_before_the_owners_thread_is_asked()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n");
            using var store = new TaskStore { QuietMs = 100 };
            Action posted = null;
            using var asked = new ManualResetEventSlim(false);
            store.Post = read => { posted = read; asked.Set(); };
            store.Open(file);

            File.WriteAllText(file, "- [ ] One\n- [ ] Two\n");
            Assert.True(asked.Wait(5000), "the change on disk was not noticed");
            Assert.Single(store.List.Tasks);   // nothing changes until the owner's thread takes it

            // the owner's thread does not go to the drive: the file cannot be opened now, and the list is still the new one
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                posted();
                Assert.Equal(2, store.List.Tasks.Count);
                Assert.Null(store.Problem);
            }
        }

        [Fact]
        public void A_file_with_a_byte_order_mark_keeps_it()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] Blåbær\n", new System.Text.UTF8Encoding(true));
            using var store = new TaskStore();
            store.Open(file);
            Assert.Equal("Blåbær", store.List.Tasks[0].Text);
            store.Add("Two", null);
            byte[] bytes = File.ReadAllBytes(file);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
            Assert.Equal("- [ ] Blåbær\n- [ ] Two\n", File.ReadAllText(file));
        }

        [Fact]
        public void A_closed_store_does_nothing()
        {
            using var store = new TaskStore();
            store.Open("");
            Assert.False(store.IsOpen);
            int changes = 0;
            bool? removed = null;
            store.Changed += (s, e) => changes++;
            store.Add("One", null);
            Assert.False(store.Refresh());
            store.RemoveDone();
            store.Undo();
            store.Remove(TaskList.ParseLine("- [ ] One"), was => removed = was);
            Assert.False(removed);
            Assert.Empty(store.List.Tasks);
            Assert.Equal(0, changes);
        }

        // ---- removing and Undo (10 Dec 2026: "an option to remove tasks") ----

        [Fact]
        public void Undo_puts_a_removed_task_back_on_its_own_line_as_it_was_written()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            const string text = "# Home\n- [ ] One\n* [X]   Two, the way I typed it   done:2026-12-01\n\nnote\n- [ ] Three  due:2026-12-11\n";
            File.WriteAllText(file, text);
            using var store = new TaskStore { QuietMs = 60000 };
            store.Open(file);
            Assert.Null(store.UndoText);

            store.Remove(store.List.Tasks[1]);
            Assert.Equal("# Home\n- [ ] One\n\nnote\n- [ ] Three  due:2026-12-11\n", File.ReadAllText(file));
            Assert.Equal("Two, the way I typed it", store.UndoText);

            store.Undo();
            Assert.Equal(text, File.ReadAllText(file));   // back on line 3, its own spelling kept
            Assert.Null(store.UndoText);
            int changes = 0;
            store.Changed += (s, e) => changes++;
            store.Undo();                                 // once only
            Assert.Equal(0, changes);
        }

        [Fact]
        public void Remove_done_takes_every_done_task_and_undo_brings_them_all_back()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            const string text = "- [x] A  done:2026-12-01\n- [ ] B\n- [x] C  done:2026-12-02\n# Later\n- [x] D\n- [ ] E\n";
            File.WriteAllText(file, text);
            using var store = new TaskStore { QuietMs = 60000 };
            store.Open(file);

            store.RemoveDone();
            Assert.Equal("- [ ] B\n# Later\n- [ ] E\n", File.ReadAllText(file));
            Assert.Equal("3 done tasks", store.UndoText);
            store.RemoveDone();                           // none left: nothing changes, Undo still offered
            Assert.Equal("- [ ] B\n# Later\n- [ ] E\n", File.ReadAllText(file));
            Assert.Equal("3 done tasks", store.UndoText);

            store.Undo();
            Assert.Equal(text, File.ReadAllText(file));
        }

        [Fact]
        public void Any_other_change_ends_the_chance_to_undo()
        {
            using var folder = new TempFolder();
            using var store = new TaskStore { QuietMs = 60000 };
            store.Open(folder.File("tasks.md"));
            store.Add("One", null);
            store.Add("Two", null);
            store.Remove(store.List.Tasks[0]);
            Assert.NotNull(store.UndoText);
            store.Add("Three", null);
            Assert.Null(store.UndoText);
            store.Undo();
            Assert.Equal(new[] { "Two", "Three" }, store.List.Tasks.Select(t => t.Text));

            store.Remove(store.List.Tasks[0]);
            store.ForgetUndo();   // the panel closed
            Assert.Null(store.UndoText);
        }

        [Fact]
        public void Undo_after_the_file_was_changed_elsewhere_puts_the_task_back_no_further_than_the_end()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n- [ ] Two\n- [ ] Three\n");
            using var store = new TaskStore { QuietMs = 60000 };
            store.Open(file);
            store.Remove(store.List.Tasks[2]);
            File.WriteAllText(file, "- [ ] Typed in an editor\n");   // shorter now
            store.Undo();
            Assert.Equal("- [ ] Typed in an editor\n- [ ] Three\n", File.ReadAllText(file));
        }

        // ---- off the owner's thread (2 Jan 2027: the file can lie on a drive that does not answer) ----

        /// <summary>What the store asks of the drive waits here until the test runs it, as Roda's worker would.</summary>
        private static Queue<Action> Worker(TaskStore store)
        {
            var parts = new Queue<Action>();
            store.OffThread = (drive, then) => parts.Enqueue(() => then(drive()));
            return parts;
        }

        [Fact]
        public void With_a_worker_the_owners_thread_does_not_go_to_the_drive()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n");
            using var store = new TaskStore { QuietMs = 60000 };
            Queue<Action> worker = Worker(store);
            int changes = 0;
            bool? edited = null;
            store.Changed += (s, e) => changes++;

            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))   // whoever goes to the file now fails
            {
                store.Open(file);
                store.Edit(TaskList.ParseLine("- [ ] One"), "One more", null, changed => edited = changed);
                Assert.Null(store.Problem);
                Assert.Empty(store.List.Tasks);
                Assert.Equal(0, changes);
            }

            worker.Dequeue()();   // the file is read
            Assert.Single(store.List.Tasks);
            Assert.Equal(1, changes);
            Assert.Null(edited);

            worker.Dequeue()();   // read again for the change, which is then made
            Assert.True(edited);
            Assert.Equal("- [ ] One\n", File.ReadAllText(file));   // not written yet
            Assert.Equal(1, changes);

            worker.Dequeue()();   // written
            Assert.Equal("- [ ] One more\n", File.ReadAllText(file));
            Assert.Equal(2, changes);
            Assert.Empty(worker);
        }

        [Fact]
        public void A_change_on_disk_noticed_while_a_change_made_here_is_being_written_does_not_part_the_list_from_the_file()
        {
            using var folder = new TempFolder();
            string file = folder.File("tasks.md");
            File.WriteAllText(file, "- [ ] One\n");
            using var store = new TaskStore { QuietMs = 100 };
            Queue<Action> worker = Worker(store);
            Action posted = null;
            using var asked = new ManualResetEventSlim(false);
            store.Post = read => { posted = read; asked.Set(); };
            store.Open(file);
            worker.Dequeue()();

            store.Add("Two", null);
            worker.Dequeue()();   // read, and the task added: its write waits for the worker
            File.WriteAllText(file, "- [ ] Typed in an editor\n");
            Assert.True(asked.Wait(5000), "the change on disk was not noticed");
            posted();
            Assert.Equal(new[] { "One", "Two" }, store.List.Tasks.Select(t => t.Text));   // what is about to be written

            worker.Dequeue()();
            Assert.Equal("- [ ] One\n- [ ] Two\n", File.ReadAllText(file));
            Assert.Equal(new[] { "One", "Two" }, store.List.Tasks.Select(t => t.Text));
        }
    }
}
