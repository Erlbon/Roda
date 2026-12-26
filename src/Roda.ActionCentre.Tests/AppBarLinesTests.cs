using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Roda.Common.Localization;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    [CollectionDefinition(nameof(AppBarLinesTests), DisableParallelization = true)]
    public class AppBarLinesTestsRunAlone { }

    /// <summary>The program panel: the launcher in its Programs room (2596A) and the rooms' tabs (2662A).</summary>
    [Collection(nameof(AppBarLinesTests))]   // alone: the panel loads compiled XAML
    public class AppBarLinesTests
    {
        private static PinnedProgram Prog(string name, bool pinned = false) => new PinnedProgram { Name = name, Path = @"C:\" + name + ".lnk", IsPinned = pinned };

        /// <summary>The panel's programs, written out by hand: a search finds the names that hold what was typed.</summary>
        private sealed class Programs : IAppBarPrograms
        {
            public List<PinnedProgram> Started { get; } = new();
            public IReadOnlyList<PinnedProgram> Pinned { get; set; } = Array.Empty<PinnedProgram>();
            public IReadOnlyList<PinnedProgram> All { get; set; } = Array.Empty<PinnedProgram>();
            public IReadOnlyList<ProgramFolder> Folders { get; set; } = Array.Empty<ProgramFolder>();
            public IReadOnlyList<PinnedProgram> Find(string query) => All.Where(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            public event EventHandler PinnedChanged { add { } remove { } }
            public event EventHandler ProgramsChanged { add { } remove { } }
            public void Start(PinnedProgram program) => Started.Add(program);
            public void StartAsOtherUser(PinnedProgram program) { }
            public void StartAsAdministrator(PinnedProgram program) { }
            public void Unpin(PinnedProgram program) { }
            public void Move(PinnedProgram program, int step) { }
            public void Pin(string exePath, string appId) { }
            public int PinFiles(string[] paths) => 0;
        }

        private sealed class Options : IAppBarOptions
        {
            public bool Pinned { get; set; }
            public string Room { get; set; } = PanelRooms.Programs;
        }

        /// <summary>A stand-in for one of the panel's interfaces: it answers the one thing the test gives it; its other lists are empty.</summary>
        public class StandIn : DispatchProxy
        {
            private (string Property, object Value) _known;

            public static T For<T>(string property = null, object value = null)
            {
                T made = Create<T, StandIn>();
                ((StandIn)(object)made)._known = ("get_" + property, value);
                return made;
            }

            protected override object Invoke(MethodInfo asked, object[] with)
            {
                Type type = asked.ReturnType;
                return asked.Name == _known.Property ? _known.Value
                    : type.IsGenericType ? Array.CreateInstance(type.GetGenericArguments()[0], 0)
                    : type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
            }
        }

        private static void OnPanelThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
                finally { AndroidRooms.Current = null; AutoTranslate.LanguageShown = "en_US"; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        /// <summary>What the launcher shows, top to bottom: each heading, then its tiles ("Heading: a, b").</summary>
        private static string Shown(AppBarPanel panel) => string.Join(" | ", panel.Launcher.Children.Cast<UIElement>().Select(part => part switch
        {
            TextBlock heading => heading.Text + ":",
            UniformGrid grid => string.Join(", ", grid.Children.OfType<Button>().Select(b => ((FrameworkElement)b.Content is StackPanel s ? ((TextBlock)s.Children[1]).Text : "?"))),
            _ => "?",
        }));

        private static Button Tile(AppBarPanel panel, string name) => panel.Launcher.Children.OfType<UniformGrid>().SelectMany(g => g.Children.OfType<Button>())
            .First(b => ((TextBlock)((StackPanel)b.Content).Children[1]).Text == name);

        [Fact]
        public void The_launcher_shows_favourites_then_folders_then_all_programs_A_to_Z()
        {
            OnPanelThread(() =>
            {
                var programs = new Programs
                {
                    Pinned = new[] { Prog("Notepad", true) },
                    All = new[] { Prog("Excel"), Prog("Notepad", true), Prog("Paint") },
                    Folders = new[] { new ProgramFolder { Name = "Office", Programs = new[] { Prog("Excel") } } },
                };
                var panel = new AppBarPanel(new Options(), programs);   // never shown

                Assert.Equal("Favourites: | Notepad | Folders: | Office | All programs: | Excel, Notepad, Paint", Shown(panel));
                Assert.Equal(Visibility.Collapsed, panel.LauncherEmpty.Visibility);
                panel.Close();
            });
        }

        [Fact]
        public void Typing_in_the_search_bar_shows_only_what_matches()
        {
            OnPanelThread(() =>
            {
                var programs = new Programs { All = new[] { Prog("Excel"), Prog("Notepad"), Prog("Paint") }, Pinned = new[] { Prog("Excel", true) } };
                var panel = new AppBarPanel(new Options(), programs);

                panel.SearchBox.Text = "pai";
                Assert.Equal("Paint", Shown(panel));   // no headings while searching: the hits only
                panel.SearchBox.Text = "zzz";
                Assert.Equal("No program matches.", panel.LauncherEmpty.Text);
                Assert.Equal(Visibility.Visible, panel.LauncherEmpty.Visibility);

                panel.SearchBox.Text = "";
                Assert.StartsWith("Favourites:", Shown(panel));
                panel.Close();
            });
        }

        [Fact]
        public void A_folder_opens_in_place_with_a_way_back_and_a_click_on_a_program_starts_it()
        {
            OnPanelThread(() =>
            {
                var programs = new Programs
                {
                    All = new[] { Prog("Excel"), Prog("Paint") },
                    Folders = new[] { new ProgramFolder { Name = "Office", Programs = new[] { Prog("Excel") } } },
                };
                var panel = new AppBarPanel(new Options(), programs);

                Tile(panel, "Office").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal("Office: | Excel", Shown(panel));
                Assert.Single(panel.FolderBack.Children);

                Tile(panel, "Excel").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(new[] { "Excel" }, programs.Started.Select(p => p.Name));

                ((Button)panel.FolderBack.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.StartsWith("Folders:", Shown(panel));
                Assert.Empty(panel.FolderBack.Children);
                panel.Close();
            });
        }

        [Fact]
        public void A_click_on_a_program_that_runs_goes_to_its_window_and_starts_no_second_copy()
        {
            OnPanelThread(() =>
            {
                var programs = new Programs { All = new[] { Prog("Excel"), Prog("Paint") } };
                var asked = new List<string>();
                var panel = new AppBarPanel(new Options(), programs, PanelSide.Left, p => { asked.Add(p.Name); return p.Name == "Excel" ? new OpenWindow { Handle = IntPtr.Zero } : null; });

                Tile(panel, "Excel").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Tile(panel, "Paint").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

                Assert.Equal(new[] { "Excel", "Paint" }, asked);
                Assert.Equal(new[] { "Paint" }, programs.Started.Select(p => p.Name));
                panel.Close();
            });
        }

        // 25 Dec 2026: only the drawing said it (a line under the tab, a mark, a dot, a ground)
        [Fact]
        public void The_panel_tells_a_screen_reader_which_room_is_shown_and_what_runs()
        {
            OnPanelThread(() =>
            {
                AutoTranslate.LanguageShown = "en_US";
                AndroidRooms.Current = StandIn.For<IAndroidRoom>("Apps", new[] { new AndroidTile { Package = "a", Name = "Clock", IsRunning = true }, new AndroidTile { Package = "b", Name = "Notes" } });
                var panel = new AppBarPanel(new Options { Room = PanelRooms.Android }, StandIn.For<IAppBarPrograms>());   // never shown
                static string Said(Panel part) => string.Join(", ", part.Children.OfType<Button>()
                    .Select(b => (b.Tag switch { AndroidTile t => t.Name, _ => b.Tag }) + "=" + UIElementAutomationPeer.CreatePeerForElement(b).GetItemStatus()));

                Assert.Equal("Programs=, Android=Selected", Said(panel.Tabs));
                Assert.Equal("Clock=Running, Notes=", Said(panel.Drawer));
                panel.ShowRoom(PanelRooms.Programs);
                Assert.Equal("Programs=Selected, Android=", Said(panel.Tabs));
                panel.Close();
            });
        }
    }
}
