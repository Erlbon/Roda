using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Roda.Common.Localization;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    [CollectionDefinition(nameof(AppBarLinesTests), DisableParallelization = true)]
    public class AppBarLinesTestsRunAlone { }

    /// <summary>The program panel: the Linux room (26 Dec 2026) and the rooms' tabs (2662A).</summary>
    [Collection(nameof(AppBarLinesTests))]   // alone: the panel loads compiled XAML
    public class AppBarLinesTests
    {
        private static LinuxProgram Prog(string name, string system = "Ubuntu") => new LinuxProgram { Name = name, Distribution = system };

        private sealed class Linux : ILinuxRoom
        {
            public LinuxState State { get; set; } = LinuxState.Programs;
            public DateTime InstallingSince => DateTime.UtcNow.AddSeconds(-65);
            public IReadOnlyList<LinuxProgram> Programs { get; set; } = Array.Empty<LinuxProgram>();
            public IReadOnlyList<string> Systems { get; set; } = new[] { "Ubuntu" };
            public event EventHandler Changed;
            public List<string> Opened { get; } = new();
            public List<string> Terminals { get; } = new();
            public int Installs { get; private set; }
            public void Refresh() { }
            public Task Open(LinuxProgram program)
            {
                Opened.Add(program.Name);
                return Task.CompletedTask;
            }
            public void OpenTerminal(string system) => Terminals.Add(system);
            public Task<LinuxSetupOffer> ReadOffer() => Task.FromResult(new LinuxSetupOffer { DistributionBytes = 418_495_746 });
            public bool Install()
            {
                Installs++;
                Turn(LinuxState.Installing);
                return true;
            }

            public void Turn(LinuxState state)
            {
                State = state;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        private sealed class Options : IAppBarOptions
        {
            public bool Pinned { get; set; }
            public string Room { get; set; } = PanelRooms.Linux;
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
                finally { AndroidRooms.Current = null; LinuxRooms.Current = null; AutoTranslate.LanguageShown = "en_US"; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        /// <summary>What the room shows, top to bottom: a heading ("Debian:") before its tiles, and what the buttons and lines say.</summary>
        private static string Shown(AppBarPanel panel) => string.Join(" | ", panel.LinuxList.Children.Cast<UIElement>().Select(part => part switch
        {
            TextBlock text => text.Text,
            Grid grid => string.Join(", ", grid.Children.OfType<Button>().Select(b => ((TextBlock)((StackPanel)b.Content).Children[1]).Text)),
            Button button => "[" + AutomationProperties.GetName(button) + "]",
            _ => "?",
        }));

        private static Button Tile(AppBarPanel panel, string name) => panel.LinuxList.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Button>())
            .First(b => ((TextBlock)((StackPanel)b.Content).Children[1]).Text == name);

        private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        private static Button Named(AppBarPanel panel, string name) => panel.LinuxList.Children.OfType<Button>().First(b => AutomationProperties.GetName(b) == name);

        [Fact]
        public void The_Linux_room_lists_the_programs_A_to_Z_a_search_narrows_them_and_a_click_starts_one()
        {
            OnPanelThread(() =>
            {
                var linux = new Linux { Programs = new[] { Prog("Inkscape"), Prog("GIMP"), Prog("gedit") } };
                LinuxRooms.Current = linux;
                var panel = new AppBarPanel(new Options());   // never shown

                Assert.Equal("gedit, GIMP, Inkscape", Shown(panel));
                panel.SearchBox.Text = "ink";
                Assert.Equal("Inkscape", Shown(panel));
                panel.SearchBox.Text = "zzz";
                Assert.Equal("No program matches.", Shown(panel));

                panel.SearchBox.Text = "gi";
                Click(Tile(panel, "GIMP"));
                Assert.Equal(new[] { "GIMP" }, linux.Opened);
                panel.Close();
            });
        }

        [Fact]
        public void With_several_systems_each_one_has_a_heading_with_its_programs_under_it()
        {
            OnPanelThread(() =>
            {
                LinuxRooms.Current = new Linux { Programs = new[] { Prog("GIMP"), Prog("Terminator", "Debian"), Prog("gedit") } };
                var panel = new AppBarPanel(new Options());

                Assert.Equal("Debian | Terminator | Ubuntu | gedit, GIMP", Shown(panel));
                panel.Close();
            });
        }

        [Fact]
        public void A_system_without_programs_is_named_and_gets_a_terminal_button_each()
        {
            OnPanelThread(() =>
            {
                var linux = new Linux { State = LinuxState.NoPrograms };
                LinuxRooms.Current = linux;
                var panel = new AppBarPanel(new Options());
                Assert.Equal("No Linux programs yet. The ones you install in Ubuntu show up here. | [Open Ubuntu's terminal]", Shown(panel));
                panel.Close();

                linux.Systems = new[] { "Ubuntu", "Debian" };
                panel = new AppBarPanel(new Options());
                Assert.Equal("No Linux programs yet. The ones you install in Ubuntu and Debian show up here. | [Open Ubuntu's terminal] | [Open Debian's terminal]", Shown(panel));
                Click(Named(panel, "Open Debian's terminal"));
                Assert.Equal(new[] { "Debian" }, linux.Terminals);
                panel.Close();
            });
        }

        [Fact]
        public void Nothing_is_installed_before_the_person_says_yes_to_the_size_that_was_shown()
        {
            OnPanelThread(() =>
            {
                var linux = new Linux { State = LinuxState.NotSetUp };
                LinuxRooms.Current = linux;
                var panel = new AppBarPanel(new Options());
                Assert.Equal(Visibility.Collapsed, panel.SearchPill.Visibility);

                Click(Named(panel, "Set up Linux programs"));
                Assert.StartsWith("Windows will download Ubuntu, about 418 MB, from Microsoft's list.", Shown(panel));
                Assert.Equal(0, linux.Installs);

                Click(Named(panel, "Not now"));
                Assert.Equal("Set up Linux programs", AutomationProperties.GetName(panel.LinuxList.Children.OfType<Button>().Single()));
                Assert.Equal(0, linux.Installs);

                Click(Named(panel, "Set up Linux programs"));
                Click(Named(panel, "Download and set up"));
                Assert.Equal(1, linux.Installs);
                var wait = (Roda.Common.Loading.WaitLine)panel.LinuxList.Children[0];
                Assert.Equal("1:05", wait.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().First().Text);

                // Windows' installer puts WSL in place and ends; the system comes after a restart
                linux.Turn(LinuxState.NeedsRestart);
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                Assert.StartsWith("WSL is in place. Windows must restart", Shown(panel));
                Assert.EndsWith("[Restart the PC]", Shown(panel));
                panel.Close();
            });
        }

        [Fact]
        public void The_question_names_the_sizes_it_could_read_and_says_so_when_it_could_not()
        {
            Assert.Equal("Windows will download Ubuntu, about 418 MB, from Microsoft's list. Windows may ask to restart.",
                AppBarPanel.QuestionText(new LinuxSetupOffer { DistributionBytes = 418_495_746 }));
            Assert.Equal("Windows will download Ubuntu, about 418 MB, from Microsoft's list. WSL itself comes on top, about 368 MB, from Microsoft's releases on GitHub. Windows may ask to restart.",
                AppBarPanel.QuestionText(new LinuxSetupOffer { DistributionBytes = 418_495_746, WslMissing = true, WslBytes = 367_788_032 }));
            Assert.Equal("Windows will download Ubuntu. The size could not be read. WSL itself comes on top. Its size could not be read. Windows may ask to restart.",
                AppBarPanel.QuestionText(new LinuxSetupOffer { WslMissing = true }));
        }

        // 25 Dec 2026: only the drawing said it (a line under the tab, a mark, a dot, a ground)
        [Fact]
        public void The_panel_tells_a_screen_reader_which_room_is_shown_and_what_runs()
        {
            OnPanelThread(() =>
            {
                AutoTranslate.LanguageShown = "en_US";
                AndroidRooms.Current = StandIn.For<IAndroidRoom>("Apps", new[] { new AndroidTile { Package = "a", Name = "Clock", IsRunning = true }, new AndroidTile { Package = "b", Name = "Notes" } });
                var panel = new AppBarPanel(new Options { Room = PanelRooms.Android });   // never shown
                static string Said(Panel part) => string.Join(", ", part.Children.OfType<Button>()
                    .Select(b => (b.Tag switch { AndroidTile t => t.Name, _ => b.Tag }) + "=" + UIElementAutomationPeer.CreatePeerForElement(b).GetItemStatus()));

                Assert.Equal("Linux=, Android=Selected", Said(panel.Tabs));
                Assert.Equal("Clock=Running, Notes=", Said(panel.Drawer));
                panel.ShowRoom(PanelRooms.Linux);
                Assert.Equal("Linux=Selected, Android=", Said(panel.Tabs));
                panel.Close();
            });
        }
    }
}
