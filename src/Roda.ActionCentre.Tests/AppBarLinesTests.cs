using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Roda.Common.Localization;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    [CollectionDefinition(nameof(AppBarLinesTests), DisableParallelization = true)]
    public class AppBarLinesTestsRunAlone { }

    /// <summary>The app bar's lines (1798A, 1800A, 1816A-1818A).</summary>
    [Collection(nameof(AppBarLinesTests))]   // alone: the panel loads compiled XAML
    public class AppBarLinesTests
    {
        private const string Firefox = @"C:\Program Files\Mozilla Firefox\firefox.exe";
        private const string Notepad = @"C:\Windows\System32\notepad.exe";
        private const string Code = @"C:\Users\x\AppData\Local\Programs\Microsoft VS Code\Code.exe";

        private static PinnedProgram Pin(string name, string target, string path = null, bool store = false) =>
            new PinnedProgram { Name = name, Target = target, Path = path ?? target, IsStoreApp = store };

        private static OpenWindow Win(long h, string exe, string title, string name = null, string appId = null) =>
            new OpenWindow { Handle = new IntPtr(h), ExePath = exe, Title = title, ProgramName = name, AppId = appId };

        [Fact]
        public void PinnedFirst_inTheirOrder_thenOpenOnesInTheOrderTheyAppeared()
        {
            var pins = new[] { Pin("Firefox", Firefox), Pin("Excel", @"C:\Office\EXCEL.EXE") };
            var windows = new[] { Win(1, Notepad, "a.txt", "Notepad"), Win(2, Firefox, "GitHub"), Win(3, Code, "roda", "Visual Studio Code") };
            List<ProgramLine> lines = AppBarLines.Build(pins, windows);
            Assert.Equal(new[] { "Firefox", "Excel", "Notepad", "Visual Studio Code" }, lines.Select(l => l.Name));
            Assert.True(lines[0].IsPinned && lines[0].IsRunning);
            Assert.True(lines[1].IsPinned && !lines[1].IsRunning);
            Assert.False(lines[2].IsPinned);
        }

        [Fact]
        public void SeveralWindowsOfOneProgram_oneLine_windowsUnderIt()
        {
            var windows = new[] { Win(1, Firefox, "GitHub"), Win(2, Notepad, "a.txt"), Win(3, Firefox, "Yr") };
            List<ProgramLine> lines = AppBarLines.Build(new PinnedProgram[0], windows);
            Assert.Equal(2, lines.Count);
            Assert.Equal(new[] { "GitHub", "Yr" }, lines[0].Windows.Select(w => w.Title));
        }

        [Fact]
        public void ProgramFile_matchesCaseInsensitively_andThroughEnvironmentVariables()
        {
            string expanded = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\notepad.exe");
            var pins = new[] { Pin("Notepad", @"%SystemRoot%\System32\notepad.exe", @"C:\Users\x\Notepad.lnk") };
            var windows = new[] { Win(1, expanded.ToUpperInvariant(), "a.txt") };
            List<ProgramLine> lines = AppBarLines.Build(pins, windows);
            Assert.Single(lines);
            Assert.Single(lines[0].Windows);
        }

        [Fact]
        public void PinnedShortcut_usesItsTarget_notTheShortcutFile()
        {
            var pins = new[] { Pin("Firefox", Firefox, @"C:\ProgramData\Start Menu\Firefox.lnk") };
            Assert.Equal("exe:" + Firefox.ToLowerInvariant(), AppBarLines.KeyOf(pins[0]));
        }

        [Fact]
        public void PinnedDocument_hasALine_butNoWindows()
        {
            var pins = new[] { Pin("Budget", @"C:\Docs\budget.xlsx") };
            List<ProgramLine> lines = AppBarLines.Build(pins, new[] { Win(1, Notepad, "a.txt") });
            Assert.Equal(2, lines.Count);
            Assert.Null(AppBarLines.KeyOf(pins[0]));
            Assert.Empty(lines[0].Windows);
        }

        [Fact]
        public void StoreApp_matchesByItsId_notByApplicationFrameHost()
        {
            const string frameHost = @"C:\Windows\System32\ApplicationFrameHost.exe";
            var pins = new[] { Pin("Calculator", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "", store: true) };
            var windows = new[]
            {
                Win(1, frameHost, "Calculator", appId: "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
                Win(2, frameHost, "Settings", "Settings", appId: "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"),
            };
            List<ProgramLine> lines = AppBarLines.Build(pins, windows);
            Assert.Equal(2, lines.Count);
            Assert.Single(lines[0].Windows);
            Assert.Equal("Settings", lines[1].Name);
        }

        [Fact]
        public void SameProgramPinnedTwice_windowsGoToTheFirstPin()
        {
            var pins = new[] { Pin("Firefox", Firefox), Pin("Firefox (2)", Firefox) };
            List<ProgramLine> lines = AppBarLines.Build(pins, new[] { Win(1, Firefox, "GitHub") });
            Assert.Single(lines[0].Windows);
            Assert.Empty(lines[1].Windows);
        }

        [Fact]
        public void OpenProgramName_fallsBackToTheFileName()
        {
            List<ProgramLine> lines = AppBarLines.Build(new PinnedProgram[0], new[] { Win(1, @"C:\Tools\putty.exe", "host") });
            Assert.Equal("putty", lines[0].Name);
            Assert.Equal(@"C:\Tools\putty.exe", lines[0].ExePath);
        }

        [Fact]
        public void FixProgramFiles_aTaskbarPinReadAs32Bit_findsTheProgramInProgramFiles()
        {
            // found live 6 Dec 2026: the Chrome pin said "Program Files (x86)", Chrome runs from "Program Files"
            const string saved = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
            const string real = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            Func<string, bool> exists = p => string.Equals(p, real, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(real, AppBarLines.FixProgramFiles(saved, exists, @"C:\Program Files", @"C:\Program Files (x86)"));
        }

        [Fact]
        public void FixProgramFiles_leavesAnExistingOrUnknownPathAlone()
        {
            const string opera = @"C:\Program Files (x86)\Opera\opera.exe";
            Assert.Equal(opera, AppBarLines.FixProgramFiles(opera, p => p == opera, @"C:\Program Files", @"C:\Program Files (x86)"));
            Assert.Equal(opera, AppBarLines.FixProgramFiles(opera, p => false, @"C:\Program Files", @"C:\Program Files (x86)"));
            const string other = @"D:\Tools\x.exe";
            Assert.Equal(other, AppBarLines.FixProgramFiles(other, p => false, @"C:\Program Files", @"C:\Program Files (x86)"));
            // and the other way round
            const string x86 = @"C:\Program Files (x86)\Old\old.exe";
            Assert.Equal(x86, AppBarLines.FixProgramFiles(@"C:\Program Files\Old\old.exe", p => p == x86, @"C:\Program Files", @"C:\Program Files (x86)"));
        }

        [Fact]
        public void PickWindow_theOneUsedLast()
        {
            var line = AppBarLines.Build(new PinnedProgram[0], new[] { Win(1, Firefox, "a"), Win(2, Firefox, "b"), Win(3, Firefox, "c") })[0];
            var used = new Dictionary<IntPtr, long> { [new IntPtr(1)] = 5, [new IntPtr(2)] = 9 };
            Assert.Equal(new IntPtr(2), AppBarLines.PickWindow(line, used).Handle);
        }

        [Fact]
        public void PickWindow_noneUsedYet_theFirstListed()
        {
            var line = AppBarLines.Build(new PinnedProgram[0], new[] { Win(7, Firefox, "a"), Win(8, Firefox, "b") })[0];
            Assert.Equal(new IntPtr(7), AppBarLines.PickWindow(line, new Dictionary<IntPtr, long>()).Handle);
            Assert.Equal(new IntPtr(7), AppBarLines.PickWindow(line, null).Handle);
        }

        [Fact]
        public void Click_runningGoesToIt_notRunningStarts_shiftAlwaysStarts()
        {
            var lines = AppBarLines.Build(new[] { Pin("Firefox", Firefox), Pin("Excel", @"C:\Office\EXCEL.EXE") }, new[] { Win(1, Firefox, "a") });
            Assert.Equal(ClickAction.BringForward, AppBarLines.ClickOn(lines[0], newCopy: false));
            Assert.Equal(ClickAction.Start, AppBarLines.ClickOn(lines[0], newCopy: true));
            Assert.Equal(ClickAction.Start, AppBarLines.ClickOn(lines[1], newCopy: false));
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

        // 25 Dec 2026: only the drawing said it (a line under the tab, a mark, a dot, a ground)
        [Fact]
        public void The_panel_tells_a_screen_reader_which_room_is_shown_what_runs_and_what_is_in_front()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    AutoTranslate.LanguageShown = "en_US";
                    AndroidRooms.Current = StandIn.For<IAndroidRoom>("Apps", new[] { new AndroidTile { Package = "a", Name = "Clock", IsRunning = true }, new AndroidTile { Package = "b", Name = "Notes" } });
                    var panel = new AppBarPanel(StandIn.For<IAppBarOptions>("Room", PanelRooms.Android), StandIn.For<IAppBarPrograms>(), line => null);   // never shown
                    static string Said(Panel part) => string.Join(", ", part.Children.OfType<Button>().Where(b => b.Tag is not OpenWindow)
                        .Select(b => (b.Tag switch { ProgramLine l => l.Name, AndroidTile t => t.Name, _ => b.Tag }) + "=" + UIElementAutomationPeer.CreatePeerForElement(b).GetItemStatus()));

                    Assert.Equal("Programs=, Android=Selected", Said(panel.Tabs));
                    Assert.Equal("Clock=Running, Notes=", Said(panel.Drawer));
                    panel.ShowRoom(PanelRooms.Programs);
                    Assert.Equal("Programs=Selected, Android=", Said(panel.Tabs));

                    var lines = AppBarLines.Build(new[] { Pin("Excel", @"C:\Office\EXCEL.EXE") }, new[] { Win(1, Notepad, "a.txt", "Notepad"), Win(2, Firefox, "GitHub", "Firefox") });
                    panel.SetLines(lines, new IntPtr(2));
                    Assert.Equal("Excel=, Notepad=Running, Firefox=In front", Said(panel.Lines));
                    panel.SetLines(lines, new IntPtr(1));
                    Assert.Equal("Excel=, Notepad=In front, Firefox=Running", Said(panel.Lines));

                    AutoTranslate.LanguageShown = "nb_NO";   // the words after a program's name were not found, glued to it
                    panel.SetLines(lines, IntPtr.Zero);
                    Assert.Equal(new object[] { "Excel (festet)", "Notepad: klikk for å gå til det, Shift+klikk for en ny kopi" },
                        panel.Lines.Children.OfType<Button>().Where(b => b.Tag is ProgramLine).Take(2).Select(b => b.ToolTip));
                    panel.Close();
                }
                catch (Exception ex) { failed = ex; }
                finally { AndroidRooms.Current = null; AutoTranslate.LanguageShown = "en_US"; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }
    }
}
