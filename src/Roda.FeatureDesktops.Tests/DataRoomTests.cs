using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Roda.FeatureDesktops.Games;
using Roda.VirtualDesktops;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (17 Dec 2026): the Data room's saved things and rules (3680B-3689A).
    [Collection("Application")]
    public class DataRoomTests
    {
        [Theory]
        [InlineData("https://acme-prod.snowflakecomputing.com/console", "acme-prod.snowflakecomputing.com", "https://acme-prod.snowflakecomputing.com/console")]
        [InlineData("  https://adb-123.azuredatabricks.net  ", "adb-123.azuredatabricks.net", "https://adb-123.azuredatabricks.net/")]
        public void A_copied_web_address_makes_an_environment_named_after_its_host(string clipboard, string name, string address)
        {
            Assert.Equal((name, address), DataRules.FromClipboard(clipboard).Value);
        }

        // a stray paste of ordinary text must not add a tab
        [Theory]
        [InlineData("")]
        [InlineData("select * from sales")]
        [InlineData("hello")]
        [InlineData("see https://a.example.com and more")]
        [InlineData("ftp://files.example.com")]
        [InlineData("https://a.example.com\nhttps://b.example.com")]
        public void Other_clipboard_text_adds_nothing(string clipboard)
        {
            Assert.Null(DataRules.FromClipboard(clipboard));
        }

        [Fact]
        public void Two_environments_on_a_tab_never_share_a_name_and_each_has_its_own_store_id()
        {
            var tab = new DataTab { Kind = DataKinds.Snowflake };
            DataEnvironment a = DataRules.Add(tab, "Prod", "https://p.example.com");
            DataEnvironment b = DataRules.Add(tab, "prod", "https://q.example.com");
            DataEnvironment c = DataRules.Add(tab, null, "https://r.example.com");

            Assert.Equal(new[] { "Prod", "prod 2", "r.example.com" }, tab.Environments.Select(e => e.Name));
            Assert.Equal(3, tab.Environments.Select(e => e.Id).Distinct().Count());
            Assert.True(a.InBrowser && b.InBrowser && c.InBrowser);   // 3681C: the browser first
        }

        [Fact]
        public void The_tabs_are_saved_and_read_back_and_what_is_broken_is_made_whole()
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop d = set.Make("MON-B", "Dell", FeatureKinds.Data, new[] { "MON-A", "MON-B" }, "MON-A");
            var tab = new DataTab { Name = "Work", Kind = DataKinds.Databricks };
            DataEnvironment env = DataRules.Add(tab, "Test", "https://t.example.com", inBrowser: false);
            env.Places.Add(new DataPlace { Name = "Monthly load", Address = "https://t.example.com/n/1" });
            d.DataTabs.Add(tab);

            FeatureDesktop back = FeatureDesktopSet.FromText(set.ToText()).ForMonitor("MON-B");
            DataEnvironment again = back.DataTabs.Single().Environments.Single();
            Assert.Equal(env.Id, again.Id);
            Assert.False(again.InBrowser);
            Assert.Equal("Monthly load", again.Places.Single().Name);

            FeatureDesktop odd = FeatureDesktopSet.FromText(
                "[{\"monitor\":\"M\",\"kind\":\"data\",\"dataTabs\":[{\"kind\":\"nonsense\",\"environments\":[{\"name\":\"x\"},{\"address\":\"https://a.example.com\",\"places\":[{\"name\":\"p\"}]}]}]}]").ForMonitor("M");
            DataTab fixedTab = odd.DataTabs.Single();
            Assert.Equal(DataKinds.Other, fixedTab.Kind);
            Assert.Equal("a.example.com", fixedTab.Environments.Single().Shown);
            Assert.NotEmpty(fixedTab.Environments.Single().Id);
            Assert.Empty(fixedTab.Environments.Single().Places);
        }

        // 3683A: DEFAULT and prod share a host, as in a real .databrickscfg; the named profile wins, a host with none gets no guess
        private const string DatabricksConfig = "[DEFAULT]\nhost = https://adb-1.12.azuredatabricks.net\n[__settings__]\n[dev]\nhost = https://adb-2.5.azuredatabricks.net\n[prod]\nhost = https://adb-1.12.azuredatabricks.net\n[twin-a]\nhost = https://adb-3.1.azuredatabricks.net/\n[twin-b]\nhost = https://adb-3.1.azuredatabricks.net\n";

        [Theory]
        [InlineData("https://adb-2.5.azuredatabricks.net/browse", "dev")]
        [InlineData("https://ADB-1.12.azuredatabricks.net", "prod")]
        [InlineData("https://adb-3.1.azuredatabricks.net", null)]
        [InlineData("https://adb-9.9.azuredatabricks.net", null)]
        public void An_environment_matches_the_one_databricks_profile_with_its_host(string address, string profile)
        {
            Assert.Equal(profile, DataTools.DatabricksProfile(DatabricksConfig, address));
        }

        [Fact]
        public void A_snowflake_environment_matches_the_connection_with_its_account()
        {
            const string toml = "[test]\naccount = \"acme_test\"\nuser = 'me'\n[prod]\naccount = \"acme-prod\"\n";
            Assert.Equal("test", DataTools.SnowflakeConnection(toml, "https://acme-test.snowflakecomputing.com/console"));
            Assert.Equal("prod", DataTools.SnowflakeConnection(toml, "https://ACME-PROD.snowflakecomputing.com"));
            Assert.Null(DataTools.SnowflakeConnection(toml, "https://other.snowflakecomputing.com"));
            Assert.Null(DataTools.SnowflakeConnection(toml, "https://app.snowflake.com/org/acct"));
        }

        [Fact]
        public void The_terminal_gets_the_matched_profile_the_host_when_none_matches_and_never_a_name_with_a_quote()
        {
            Assert.Equal("$env:DATABRICKS_CONFIG_PROFILE = 'dev'", DataTools.TerminalCommand(DataKinds.Databricks, "https://adb-2.5.azuredatabricks.net", DatabricksConfig, null));
            Assert.Equal("$env:DATABRICKS_HOST = 'https://adb-9.9.azuredatabricks.net'", DataTools.TerminalCommand(DataKinds.Databricks, "https://adb-9.9.azuredatabricks.net/x", DatabricksConfig, null));
            Assert.Equal("$env:SNOWFLAKE_DEFAULT_CONNECTION_NAME = 'prod'", DataTools.TerminalCommand(DataKinds.Snowflake, "https://acme-prod.snowflakecomputing.com", null, "[prod]\naccount = 'acme-prod'\n"));
            Assert.Equal("", DataTools.TerminalCommand(DataKinds.Snowflake, "https://acme-prod.snowflakecomputing.com", null, "[\"p'rod\"]\naccount = 'acme-prod'\n"));
            Assert.Equal("", DataTools.TerminalCommand(DataKinds.Snowflake, "https://x.snowflakecomputing.com", null, null));
        }

        // 25 Dec 2026: the tabs were only drawn, so a screen reader found no buttons there and the keyboard went past them
        [Fact]
        public void The_tabs_and_pencils_are_buttons_that_keep_the_persons_own_names_and_say_which_one_is_chosen() => OnSta(() =>
        {
            UseTheme();
            AutoTranslate.LanguageShown = "nb_NO";
            AutoTranslate.Install();

            // three names that are words of Roda's too, and a tab without a name
            var settings = new DataEnvironment { Name = "Settings", Places = { new DataPlace { Name = "Nightly" }, new DataPlace { Name = "Jobs" } } };
            var work = new DataTab { Name = "Programs", Environments = { settings } };
            var window = new DataRoomWindow(new FeatureDesktop { DataTabs = { work, new DataTab { Kind = DataKinds.Other } } }, () => { });
            var content = (DockPanel)window.Content;   // laid out here, never shown
            string Said(int row)
            {
                content.Measure(new Size(800, 600));
                content.Arrange(new Rect(0, 0, 800, 600));
                content.UpdateLayout();
                return string.Join(" | ", Buttons(content.Children[row]).Select(b => (b.GetName() + " " + b.GetItemStatus()).Trim()));
            }

            Assert.Equal("Programs Valgt | Annet | Legg til en fane", Said(0));
            Assert.Equal("Settings Valgt | Endre Settings | Legg til et miljø", Said(1));
            Assert.Equal("Konsoll | Nightly | Jobs | + sted | Verktøy", Said(2));
            Assert.Equal(new[] { "Programs", "Annet", "+" }, Words(content.Children[0]));
            Assert.Equal(new[] { "Settings", "✎", "+ lenke" }, Words(content.Children[1]));

            // a place taken away with the keys: the keyboard was lost with the strip that was drawn before
            using (InAHiddenWindow(window))
            {
                Button nightly = ((StackPanel)content.Children[2]).Children.OfType<Button>().Single(b => b.Content is TextBlock { Text: "Nightly" });
                nightly.Focus();
                ((MenuItem)nightly.ContextMenu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal("Jobs", ((Keyboard.FocusedElement as Button)?.Content as TextBlock)?.Text);
            }

            ((IInvokeProvider)Buttons(content.Children[0]).ElementAt(1).GetPattern(PatternInterface.Invoke)).Invoke();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.Equal("Programs | Annet Valgt | Legg til en fane", Said(0));
            Assert.Equal("Legg til et miljø", Said(1));
        });

        // 25 Dec 2026: the screens drawn on the Feature desktops page could be picked with the mouse only
        [Fact]
        public void A_screen_on_the_page_is_a_button_that_the_keyboard_and_a_screen_reader_pick_and_the_keyboard_stays_on() => OnSta(() =>
        {
            AutoTranslate.LanguageShown = "en_US";
            var screens = new List<FeatureDesktopHost.PageScreen>
            {
                new FeatureDesktopHost.PageScreen { MonitorId = "A", Name = "Left", Number = 1, IsMain = true, Bounds = new System.Drawing.Rectangle(0, 0, 1920, 1080) },
                new FeatureDesktopHost.PageScreen { MonitorId = "B", Name = "Right", Number = 2, Bounds = new System.Drawing.Rectangle(1920, 0, 1920, 1080) },
            };
            string picked = "A";
            var drawing = new Canvas { Width = 470, Height = 170 };
            void Draw() => FeatureDesktopsPage.DrawScreens(drawing, screens, picked, id => { picked = id; Draw(); });
            Draw();
            using HwndSource hidden = InAHiddenWindow(drawing);
            List<Roda.Common.DecoBorder> Boxes() => drawing.Children.OfType<Roda.Common.DecoBorder>().ToList();
            string Said(UIElement box)
            {
                AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(box);
                return (peer.GetName() + " " + peer.GetItemStatus()).Trim();
            }
            void Press(UIElement on, Key key) => on.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

            Assert.Equal(new[] { "1 · Left, Main screen Selected", "2 · Right, Ordinary" }, Boxes().Select(b => Said(b)));

            // the keys: the keyboard is on the second screen and Space picks it; the screens are drawn anew, and the keyboard must be on it still
            Roda.Common.DecoBorder second = Boxes()[1];
            second.Focus();
            Press(second, Key.Space);
            Assert.Equal("B", picked);
            Assert.NotSame(second, Boxes()[1]);
            Assert.True(Boxes()[1].IsKeyboardFocused, "the keyboard was lost with the screens that were drawn before");
            Assert.Equal(new[] { "1 · Left, Main screen", "2 · Right, Ordinary Selected" }, Boxes().Select(b => Said(b)));

            // a screen reader's press, and a click
            ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(Boxes()[0]).GetPattern(PatternInterface.Invoke)).Invoke();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.Equal("A", picked);
            Boxes()[1].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            Assert.Equal("B", picked);
        });

        // 25 Dec 2026: the volume wedge beside the music player's buttons took the mouse only
        [Fact]
        public void The_volume_wedge_is_a_slider_that_the_keys_a_screen_reader_and_the_mouse_move() => OnSta(() =>
        {
            AutoTranslate.LanguageShown = "en_US";
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());   // the view reads the game's sounds and comes back here
            (int Percent, bool Muted) speaker = (40, false);
            var asked = new List<int>();
            var (current, set) = (SpeakerVolume.Current, SpeakerVolume.Set);
            try
            {
                SpeakerVolume.Current = () => speaker;
                SpeakerVolume.Set = percent => { asked.Add(percent); speaker = (percent, percent == 0); };   // 0 mutes, as the real one does
                var source = new GameMusicSource
                {
                    Player = new GameMusic((game, id, file) => file, (game, sound) => false),
                    Sounds = game => Array.Empty<GameSound>(),
                    MissingPart = () => null,
                };
                var view = new GameMusicView(source, new GameEntry("monkey", null, "Monkey Island", 1, null));
                using HwndSource hidden = InAHiddenWindow(view);
                view.ShowPlaying();
                FrameworkElement wedge = All(view).OfType<FrameworkElement>().Single(e => "Volume".Equals(e.ToolTip));

                Assert.True(wedge.Focusable, "the keyboard cannot reach the volume wedge");
                AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(wedge);
                var range = (IRangeValueProvider)peer.GetPattern(PatternInterface.RangeValue);
                Assert.Equal((AutomationControlType.Slider, "Volume", 40.0), (peer.GetAutomationControlType(), peer.GetName(), range.Value));
                Assert.Empty(asked);   // showing the speaker's level asks nothing of it

                // the volume menu's keys: 2 a step, 10 a page, Home mutes, End is full
                foreach (Key key in new[] { Key.Right, Key.PageUp, Key.Left, Key.PageDown, Key.Home, Key.Right, Key.End })
                    wedge.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(wedge), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
                Assert.Equal(new[] { 42, 52, 50, 40, 0, 2, 100 }, asked);
                range.SetValue(30);
                Assert.Equal(30, asked[^1]);

                // the speaker moved by something else is shown and not asked for again; muted shows none of it
                int before = asked.Count;
                speaker = (70, false);
                view.ShowPlaying();
                Assert.Equal((70.0, before), (range.Value, asked.Count));
                speaker = (70, true);
                view.ShowPlaying();
                Assert.Equal((0.0, before), (range.Value, asked.Count));

                // the mouse still takes hold of the wedge and lets go; a press comes first on its way down, then on its way up
                var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
                wedge.RaiseEvent(press);
                press.RoutedEvent = Mouse.MouseDownEvent;
                wedge.RaiseEvent(press);
                Assert.True(wedge.IsMouseCaptured, "the press did not reach the wedge");
                wedge.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
                Assert.False(wedge.IsMouseCaptured, "the release did not reach the wedge");
            }
            finally { (SpeakerVolume.Current, SpeakerVolume.Set) = (current, set); }
        });

        [Fact]
        public void The_boxes_of_the_dialog_are_named_by_the_words_before_them() => OnSta(() =>
        {
            AutoTranslate.LanguageShown = "en_US";
            var dialog = new DataEntryDialog("Add", "Test", "https://acme.example/", true, DataKinds.Snowflake);
            var grid = (Grid)((StackPanel)dialog.Content).Children[0];
            using HwndSource hidden = InAHiddenWindow(dialog);
            Assert.Equal(new[] { "Name", "Name", "Kind", "Kind", "Address", "Address", "Open in", "Open in" },   // the words, then their box
                grid.Children.Cast<UIElement>().Select(part => UIElementAutomationPeer.CreatePeerForElement(part).GetName()));
        });

        // "{0} is playing" is one of Roda's texts: the name must not be taken for it
        [Fact]
        public void The_title_over_a_new_place_is_translated_around_the_persons_own_name() => OnSta(() =>
        {
            AutoTranslate.LanguageShown = "nb_NO";
            AutoTranslate.Install();
            DataEntryDialog dialog = DataRoomWindow.AddPlaceDialog(new DataEnvironment { Name = "Nobody is playing" });
            dialog.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));   // as when it is shown
            Assert.Equal("Legg til et sted i Nobody is playing", dialog.Title);
        });

        /// <summary>What the window holds, in a window that is never shown: it can have the keyboard and is read as on the screen.</summary>
        private static HwndSource InAHiddenWindow(Window window)
        {
            var content = (Visual)window.Content;
            window.Content = null;
            return InAHiddenWindow(content);
        }

        /// <summary>The window is message-only and WS_EX_NOACTIVATE: it does not take the keyboard from the program in front.</summary>
        private static HwndSource InAHiddenWindow(Visual content)
        {
            var window = new HwndSource(new HwndSourceParameters("test", 800, 600) { ParentWindow = (IntPtr)(-3), WindowStyle = 0, ExtendedWindowStyle = 0x08000000 }) { RootVisual = content };
            SetFocus(window.Handle);
            return window;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr window);

        /// <summary>The styles ButtonLook asks the application for. A test process has one application, so the classes that use this share a collection.</summary>
        internal static void UseTheme()
        {
            ResourceDictionary theme = (Application.Current ?? new Application()).Resources;
            foreach (string style in new[] { "RodaButton", "RodaTextBox", "RodaPasswordBox", "RodaComboBox", "RodaCheckBox", "RodaRadioButton", "SettingsListBox", "SettingsListView", "SettingsListHeader" })
                theme[style] = new Style();
        }

        [Fact]
        public void A_window_that_a_Roda_ended_by_force_left_without_its_frame_gets_it_back() => OnSta(() =>
        {
            const int frame = 0x00C00000 | 0x00040000;   // a title bar and a border that resizes
            using var window = new HwndSource(new HwndSourceParameters("left behind") { WindowStyle = frame, Width = 100, Height = 100 });   // never shown
            long before = Native.Style(window.Handle);
            Native.SetProp(window.Handle, FeatureDesktopHost.FrameNote, new IntPtr(before));
            Native.SetWindowLongPtr(window.Handle, Native.GWL_STYLE, new IntPtr(before & ~(long)frame));

            FeatureDesktopHost.GiveLeftoversBack(window.Handle);

            Assert.Equal(before, Native.Style(window.Handle));
            Assert.Equal(IntPtr.Zero, Native.GetProp(window.Handle, FeatureDesktopHost.FrameNote));
        });

        /// <summary>28 Dec 2026: the Claude window showed on the Games desktop, still on every desktop after a Roda that hung.</summary>
        [Fact]
        public void A_window_that_a_Roda_ended_by_force_left_on_every_desktop_goes_back_to_one() => OnSta(() =>
        {
            using var rodas = new HwndSource(new HwndSourceParameters("in a room"));   // never shown
            using var users = new HwndSource(new HwndSourceParameters("the user's own choice"));
            var windows = new Pins();
            windows.On.Add(users.Handle);
            var room = new HashSet<IntPtr> { rodas.Handle, users.Handle };
            FeatureDesktopHost.KeepOnEveryDesktop(new HashSet<IntPtr>(), room, windows);
            Assert.Equal(room, windows.On);

            var next = new HashSet<IntPtr>();   // the next Roda knows only what the windows tell
            foreach (IntPtr w in room) FeatureDesktopHost.TakeOverEveryDesktop(w, next);
            FeatureDesktopHost.KeepOnEveryDesktop(next, room, windows);
            Assert.Equal(room, windows.On);

            FeatureDesktopHost.KeepOnEveryDesktop(next, new HashSet<IntPtr>(), windows);
            Assert.Equal(new[] { users.Handle }, windows.On);
            Assert.Equal(IntPtr.Zero, Native.GetProp(rodas.Handle, FeatureDesktopHost.EveryDesktopNote));
        });

        private sealed class Pins : IEveryDesktopPins
        {
            public HashSet<IntPtr> On { get; } = new HashSet<IntPtr>();
            public bool? IsWindowOnEveryDesktop(IntPtr hwnd) => On.Contains(hwnd);
            public bool SetWindowOnEveryDesktop(IntPtr hwnd, bool on) => on ? On.Add(hwnd) : On.Remove(hwnd);
            public bool? IsProgramOnEveryDesktop(IntPtr hwnd) => false;
            public bool SetProgramOnEveryDesktop(IntPtr hwnd, bool on) => false;
        }

        internal static void OnSta(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        /// <summary>Everything drawn under a part.</summary>
        private static IEnumerable<DependencyObject> All(DependencyObject under) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(under))
            .Select(i => VisualTreeHelper.GetChild(under, i)).SelectMany(child => All(child).Prepend(child));

        /// <summary>The words that are drawn.</summary>
        internal static IEnumerable<string> Words(DependencyObject under) => under is TextBlock text ? new[] { text.Text }
            : Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(under)).SelectMany(i => Words(VisualTreeHelper.GetChild(under, i)));

        /// <summary>What a screen reader finds as a button and the keyboard stops at.</summary>
        private static IEnumerable<AutomationPeer> Buttons(DependencyObject under)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(under, i);
                if (child is UIElement { Focusable: true } e && UIElementAutomationPeer.CreatePeerForElement(e) is AutomationPeer peer
                    && peer.GetAutomationControlType() == AutomationControlType.Button) yield return peer;
                foreach (AutomationPeer inside in Buttons(child)) yield return inside;
            }
        }
    }
}
