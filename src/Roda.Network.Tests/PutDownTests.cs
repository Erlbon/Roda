using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Roda.Common;
using Roda.MenuBar.PutDown;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>Putting a job down and picking it up (4253A), on made-up windows: no real window is read, closed or opened.</summary>
    public sealed class PutDownTests : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("roda-put-down-").FullName;
        private readonly PretendWindows _pc = new PretendWindows();
        private readonly JobStore _store;
        private readonly string _budget, _letter, _tax;

        public PutDownTests()
        {
            _store = new JobStore(Path.Combine(_root, "PutDown"));
            _tax = Directory.CreateDirectory(Path.Combine(_root, "Tax")).FullName;
            _budget = Path.Combine(_tax, "Budget.xlsx");
            _letter = Path.Combine(_root, "Letter.docx");
            File.WriteAllText(_budget, "");
            File.WriteAllText(_letter, "");
        }

        public void Dispose() => Directory.Delete(_root, true);

        private sealed class PretendWindows : IJobWindows
        {
            private long _next = 100;
            public readonly List<JobWindow> There = new List<JobWindow>();
            public readonly List<string> AskedToClose = new List<string>();
            public readonly List<string> Started = new List<string>();
            public readonly List<JobPlace> Placed = new List<JobPlace>();
            /// <summary>Programs that ask to save, or show no window when they are started.</summary>
            public readonly HashSet<string> Stubborn = new HashSet<string>();
            public Action OnAsk = () => { };

            public JobWindow Add(string program, string title, params string[] files)
            {
                bool folders = program == "explorer.exe";
                var window = new JobWindow
                {
                    Mark = new WindowMark(_next++, 7, 1), Program = @"C:\Programs\" + program, ProgramName = program, Title = title, Class = folders ? "CabinetWClass" : "",
                    Place = new JobPlace(10, 10, 800, 600, JobShown.Normal), OwnFiles = folders ? Array.Empty<string>() : files, Folders = folders ? files : Array.Empty<string>(),
                };
                There.Add(window);
                return window;
            }

            public List<JobWindow> Open() => There.ToList();
            public List<PlannedWindow> Plan(IEnumerable<JobWindow> windows) => windows.Select(w => WindowRules.Plan(w, Array.Empty<OpenedItem>())).ToList();
            public bool IsOpen(WindowMark window) => There.Any(w => w.Mark == window);

            public string Ask(WindowMark window)
            {
                OnAsk();
                JobWindow asked = There.Single(w => w.Mark == window);
                AskedToClose.Add(asked.ProgramFile);
                if (!Stubborn.Contains(asked.ProgramFile)) There.Remove(asked);
                return null;
            }

            public string Start(JobItem item)
            {
                string program = Path.GetFileName(item.Program);
                Started.Add(program);
                if (!Stubborn.Contains(program)) Add(program, item.Path == null ? program : Path.GetFileName(item.Path) + " - " + program, item.Path == null ? Array.Empty<string>() : new[] { item.Path });
                return null;
            }

            public void Place(WindowMark window, JobPlace place) => Placed.Add(place);
        }

        private PutDownRun Put(string name) => new PutDownRun(_pc, _store, name, new DateTime(2026, 12, 22), _pc.Plan(_pc.Open()));

        private Job Stored() => Assert.Single(_store.All()).Job;

        [Fact]
        public void The_record_is_on_disk_before_the_first_window_is_asked_and_a_window_that_stays_open_is_not_counted()
        {
            _pc.Add("excel.exe", "Budget.xlsx - Excel", _budget);
            _pc.Add("winword.exe", "Letter - Word", _letter);
            _pc.Add("explorer.exe", "Tax", _tax);
            _pc.Add("firefox.exe", "My secret page - Private Browsing");
            _pc.Stubborn.Add("winword.exe");
            _pc.OnAsk = () => Assert.Equal(3, Stored().Items.Count);

            PutDownRun run = Put("Tax 2026");
            run.Begin();
            Assert.Equal(new[] { "excel.exe", "winword.exe", "explorer.exe" }, _pc.AskedToClose);
            Assert.False(run.Step());
            run.LeaveRest();

            Assert.Equal(new[] { "closed", "still open", "closed", "stays open" }, run.Now.Select(l => l.State));
            Assert.Equal(new[] { ("Budget.xlsx", true), ("Letter.docx", false), ("Tax", true) }, Stored().Items.Select(i => (i.Name, i.Down)));
            string onDisk = string.Concat(Directory.GetFiles(Path.Combine(_root, "PutDown")).Select(File.ReadAllText));
            Assert.DoesNotContain("firefox", onDisk);
            Assert.DoesNotContain("secret", onDisk);

            // Word is still open: it is left alone, and is not opened a second time
            var up = new PickUpRun(_pc, _store, Stored());
            up.Begin();
            Assert.Equal(new[] { "excel.exe", "explorer.exe" }, _pc.Started);
        }

        [Fact]
        public void Nothing_is_asked_to_close_when_the_record_cannot_be_written()
        {
            File.WriteAllText(Path.Combine(_root, "PutDown"), "a file where the folder should be");
            _pc.Add("excel.exe", "Budget.xlsx - Excel", _budget);

            Assert.ThrowsAny<IOException>(() => Put("Tax").Begin());
            Assert.Empty(_pc.AskedToClose);
        }

        [Fact]
        public void The_record_goes_only_when_everything_is_back_and_picking_up_again_opens_only_the_rest()
        {
            _pc.Add("excel.exe", "Budget.xlsx - Excel", _budget);
            _pc.Add("winword.exe", "Letter.docx - Word", _letter);
            _pc.Add("excel.exe", "Book1 - Excel");
            PutDownRun down = Put("Tax");
            down.Begin();
            Assert.True(down.Step());
            Assert.Empty(_pc.There);

            _pc.Stubborn.Add("winword.exe");
            var up = new PickUpRun(_pc, _store, Stored());
            up.Begin();
            Assert.False(up.Step());   // a window counts when it is seen twice
            Assert.Equal(3, Stored().Items.Count);
            Assert.False(up.Step());
            up.Step();
            up.Step();
            up.Stop();
            Assert.Equal(new[] { "back", "did not come back", "back" }, up.Now.Select(l => l.State));
            Assert.Equal("Letter.docx", Assert.Single(Stored().Items).Name);
            Assert.Equal(2, _pc.Placed.Count);

            _pc.Stubborn.Clear();
            _pc.Started.Clear();
            var again = new PickUpRun(_pc, _store, Stored());
            again.Begin();
            again.Step();
            Assert.True(again.Step());
            Assert.Equal(new[] { "winword.exe" }, _pc.Started);
            Assert.Empty(_store.All());
            Assert.Empty(Directory.GetFiles(Path.Combine(_root, "PutDown")));

            // a job whose record could not be deleted opens nothing twice
            _pc.Started.Clear();
            var twice = new PickUpRun(_pc, _store, new Job { Id = Guid.NewGuid(), Name = "Tax", Items = _pc.Plan(_pc.Open()).SelectMany(p => p.Items).Select(i => i with { Down = true }).ToList() });
            twice.Begin();
            Assert.Empty(_pc.Started);
        }

        [Fact]
        public void A_damaged_record_is_shown_and_left_on_disk()
        {
            _pc.Add("excel.exe", "Budget.xlsx - Excel", _budget);
            Put("Tax").Begin();
            string file = _store.All()[0].File;
            File.WriteAllText(file, File.ReadAllText(file).Substring(0, 60));

            StoredJob damaged = Assert.Single(_store.All());
            Assert.Null(damaged.Job);
            Assert.True(File.Exists(file));
        }

        [Theory]
        [InlineData("Budget.xlsx - Excel", "Budget.xlsx")]
        [InlineData("Budget  -  Excel", "Budget.xlsx")]              // Windows hides the endings
        [InlineData("*Budget.xlsx - Notepad", "Budget.xlsx")]
        [InlineData("Tax 2026 - Budget.xlsx - Program", "Budget.xlsx")]
        [InlineData("Old Budget.xlsx - Excel", null)]
        [InlineData("Budget.xlsx.bak - Program", null)]
        [InlineData("Book1 - Excel", null)]
        public void A_file_is_known_only_when_the_program_was_given_it_and_the_title_names_it(string title, string expected)
        {
            JobWindow window = _pc.Add("excel.exe", title, _budget, _letter);
            Assert.Equal(expected, Path.GetFileName(WindowRules.FileOf(window, Array.Empty<OpenedItem>())));
        }

        [Fact]
        public void A_file_from_Windows_list_must_be_there_be_opened_since_the_program_started_and_be_the_only_one()
        {
            DateTime start = new DateTime(2026, 12, 22, 10, 0, 0);
            JobWindow window = _pc.Add("notepad.exe", "Budget.xlsx - Notepad") with { Started = start };
            OpenedItem Noted(string path, int minutes) => new OpenedItem { Path = path, Name = Path.GetFileName(path), Opened = start.AddMinutes(minutes) };

            Assert.Equal(_budget, WindowRules.FileOf(window, new[] { Noted(_budget, 5) }));
            Assert.Null(WindowRules.FileOf(window, new[] { Noted(_budget, -5) }));
            Assert.Null(WindowRules.FileOf(window, new[] { Noted(Path.Combine(_root, "gone", "Budget.xlsx"), 5) }));
            string other = Path.Combine(_root, "Budget.xlsx");
            File.WriteAllText(other, "");
            Assert.Null(WindowRules.FileOf(window, new[] { Noted(_budget, 5), Noted(other, 6) }));
        }

        [Fact]
        public void Windows_that_would_lose_work_are_never_asked_to_close()
        {
            JobWindow plain = _pc.Add("paint.exe", "Untitled - Paint");
            string Stays(JobWindow w) => WindowRules.Plan(w, Array.Empty<OpenedItem>()).StaysOpen;

            Assert.Null(Stays(plain));
            Assert.All(new[]
            {
                plain with { AboveRoda = true }, plain with { Blocked = true }, plain with { Browser = true }, plain with { Class = "ConsoleWindowClass" },
                plain with { Class = "CASCADIA_HOSTING_WINDOW_CLASS" }, plain with { Program = @"C:\Q\qemu-system-x86_64.exe" },
                plain with { Program = @"C:\Windows\explorer.exe", Class = "OperationStatusWindow" },
            }, w => Assert.NotNull(Stays(w)));
        }

        [Fact]
        public void A_window_from_a_screen_that_is_gone_ends_on_the_main_one()
        {
            Rect main = new Rect(0, 40, 1920, 1000), second = new Rect(1920, 0, 1920, 1040);
            var place = new JobPlace(2500, 100, 1000, 700, JobShown.Normal);
            Rect at = new Rect(2500, 100, 1000, 700);

            Assert.Equal(at, WindowRules.Fit(place, new[] { main, second }));
            Rect moved = WindowRules.Fit(place, new[] { main });
            Assert.True(main.Contains(moved));
            Assert.Equal(at.Size, moved.Size);
            Assert.True(main.Contains(WindowRules.Fit(new JobPlace(100, -300, 800, 800, JobShown.Normal), new[] { main })));   // its top would be out of reach
        }
    }
}
