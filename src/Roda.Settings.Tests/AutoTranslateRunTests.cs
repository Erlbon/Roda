// Roda addition (10 Dec 2026, worklist W1). The run-time translation of plain texts (AutoTranslate) hung on WPF's Loaded
// event, which WPF raises only on elements that have a Loaded handler of their own. A plain TextBlock never got it, so
// "Settings", "Show desktop" and "Window list" stayed English while the bound texts were Norwegian. This test puts real
// elements in a real (invisible, off-screen) window and reads what they show.
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;
using Roda.Common.Localization;
using Xunit;

namespace Roda.Settings.Tests
{
    [Collection("Language shown")]
    public class AutoTranslateRunTests
    {
        // The first read of the language also writes it. Done before any test runs: a test on another thread, in the middle of that first
        // read, wrote English over the Norwegian set below.
        [ModuleInitializer]
        internal static void Read_the_language_first() => _ = AutoTranslate.LanguageShown;

        [Fact]
        public void Plain_texts_in_a_window_are_shown_in_Norwegian_and_drawing_buttons_get_a_name()
        {
            string tb = null, button = null, header = null, name = null, helpOfTextButton = null, iconName = null;
            string nameInList = null, helpInList = null, nameOfData = null;
            InNorwegian(() =>
            {
                var text = new TextBlock { Text = "Settings" };
                var menuHeader = new TextBlock { Text = "Window list" };
                var item = new MenuItem { Header = menuHeader };
                var menu = new Menu();
                menu.Items.Add(item);
                var textButton = new Button { Content = "Show desktop", ToolTip = "Every open window, with full titles." };
                var drawingButton = new Button { Content = new System.Windows.Shapes.Path { Data = System.Windows.Media.Geometry.Parse("M0,0 L8,8"), Stroke = System.Windows.Media.Brushes.Black }, ToolTip = "Keep the panel open" };
                // a list's template: a button whose word stands under a drawing, and one named after the row's own data
                var list = new ItemsControl
                {
                    ItemsSource = new[] { "Settings" },
                    ItemTemplate = (DataTemplate)XamlReader.Parse(
                        "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel>" +
                        "<Button ToolTip='Sleep' AutomationProperties.Name='Sleep'><StackPanel><TextBlock Text='Sleep'/></StackPanel></Button>" +
                        "<Button Content='...'><Button.Style><Style TargetType='Button'><Setter Property='AutomationProperties.Name' Value='{Binding}'/></Style></Button.Style></Button>" +
                        "</StackPanel></DataTemplate>")
                };
                Window window = Show(text, menu, textButton, drawingButton, list);
                tb = text.Text;
                button = (string)textButton.Content;
                header = menuHeader.Text;
                helpOfTextButton = System.Windows.Automation.AutomationProperties.GetHelpText(textButton);
                iconName = System.Windows.Automation.AutomationProperties.GetName(drawingButton);
                name = System.Windows.Automation.AutomationProperties.GetName(textButton);
                var row = (StackPanel)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(0), 0);
                nameInList = AutomationProperties.GetName(row.Children[0]);
                helpInList = AutomationProperties.GetHelpText(row.Children[0]);
                nameOfData = AutomationProperties.GetName(row.Children[1]);
                window.Close();
            });

            Assert.Equal("Innstillinger", tb);
            Assert.Equal("Vindusliste", header);
            Assert.Equal("Vis skrivebordet", button);
            Assert.Equal("Hold panelet åpent", iconName);
            Assert.True(string.IsNullOrEmpty(name), "a button with words keeps its words as its name");
            Assert.False(string.IsNullOrEmpty(helpOfTextButton), "its tooltip becomes the help text");
            Assert.Equal("Hvilemodus", nameInList);
            Assert.Equal("", helpInList);   // the tooltip says the same: not read twice
            Assert.Equal("Settings", nameOfData);   // a program's or a file's name is never translated
        }

        // Every text from a template made WPF lay out all of Roda's windows once more, so the Settings menu took seconds to open
        [Fact]
        public void Texts_from_templates_are_translated_in_one_layout()
        {
            InNorwegian(() =>
            {
                var list = new ItemsControl
                {
                    ItemTemplate = (DataTemplate)XamlReader.Parse(
                        "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel>" +
                        "<TextBlock Text='Sleep'/><TextBlock/><TextBlock><Bold><Run Text='Settings'/></Bold><Run Text=' 3'/></TextBlock>" +
                        "<TextBlock><TextBlock.Style><Style TargetType='TextBlock'><Setter Property='Text' Value='Machines'/></Style></TextBlock.Style></TextBlock>" +
                        "</StackPanel></DataTemplate>")
                };
                Window window = Show(list);
                int layouts = 0;
                list.LayoutUpdated += (s, e) => layouts++;
                for (int i = 0; i < 20; i++) list.Items.Add(i);
                window.UpdateLayout();
                Assert.InRange(layouts, 1, 3);

                var row = (StackPanel)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(19), 0);
                Assert.Equal(new[] { "Hvilemodus", "", "Innstillinger 3", "Maskiner" },
                    row.Children.Cast<TextBlock>().Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));
                window.Close();
            });
        }

        // "Settings" is a program of Windows' as well as a word of Roda's: a name out of the user's data was shown and said as "Innstillinger"
        [Fact]
        public void A_name_out_of_the_users_data_is_shown_and_said_as_it_is()
        {
            InNorwegian(() =>
            {
                static UIElement Drawing() => new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = Brushes.Black };

                var name = new TextBlock { Text = "Settings" };
                AutoTranslate.SetKeep(name, true);
                var program = new Button { Content = name };
                program.SetBinding(FrameworkElement.ToolTipProperty, new Binding { Source = "Machines" });
                var picture = new Button { Content = Drawing() };
                picture.SetBinding(FrameworkElement.ToolTipProperty, new Binding { Source = "Settings" });
                var rodas = new Button { Content = Drawing(), ToolTip = "Settings" };

                Window window = Show(program, picture, rodas);
                Assert.Equal("Settings", name.Text);
                Assert.Equal("Settings", Said(program));
                Assert.Equal("Machines", AutomationProperties.GetHelpText(program));
                Assert.Equal("Settings", Said(picture));
                Assert.Equal("Settings", TipShownOn(picture));
                Assert.Equal("Innstillinger", Said(rodas));
                Assert.Equal("Innstillinger", TipShownOn(rodas));
                window.Close();
            });
        }

        // Words beside an icon gave a button or a menu line no name: WPF reads its words only when one text is all it holds
        [Fact]
        public void A_button_or_a_line_is_named_by_the_words_it_shows_beside_its_icon_as_they_are_now()
        {
            InNorwegian(() =>
            {
                static UIElement Icon() => new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = Brushes.Black };
                static TextBlock AtTheRight(TextBlock text) { DockPanel.SetDock(text, Dock.Right); return text; }

                var count = new TextBlock { Text = "3" };
                var badge = new Border { Child = count };
                var jobs = new Button { Content = new StackPanel { Children = { Icon(), new TextBlock { Text = "Tasks" }, badge } } };
                // the user's own word is bound; what a DockPanel has at its right end is put in first
                var file = new TextBlock();
                file.SetBinding(TextBlock.TextProperty, new Binding { Source = "Settings" });
                var line = new MenuItem { Header = new DockPanel { Children = { AtTheRight(new TextBlock { Text = "12:00" }), AtTheRight(new TextBlock { Text = "4 kB" }), Icon(), file } } };
                var more = new Button { Content = "More" };
                var lineWithButton = new MenuItem { Header = new StackPanel { Children = { new TextBlock { Text = "Machines" }, more, new TextBlock { Text = "Programs" } } } };
                var play = new Button { Content = Icon(), ToolTip = "Pause" };
                var close = new Button { Content = "×", ToolTip = "Close" };
                var named = new Button { Content = new StackPanel { Children = { Icon(), new TextBlock { Text = "Tasks" } } } };
                AutomationProperties.SetName(named, "Jobs");
                var machine = new Button { Content = "…" };
                AutomationProperties.SetName(machine, AccessibleNames.Escape("Kontor_PC"));
                // a program's own name, in a text that is taken for a word of Roda's, under a letter that is its icon
                var windows = new TextBlock { Text = "3 windows" };
                var program = new Button { Content = new StackPanel { Children = { new TextBlock { Text = "S" }, new TextBlock { Text = "Settings" }, windows } } };
                AccessibleNames.Say(program, "Settings", windows);

                Window window = Show(jobs, new Menu { Items = { line, lineWithButton } }, play, close, named, machine, program);
                Assert.Equal("Oppgaver, 3", Said(jobs));
                Assert.Equal("Settings, 4 kB, 12:00", Said(line));
                Assert.Equal("Maskiner", Said(lineWithButton));
                Assert.Equal("Lukk", Said(close));
                Assert.Equal("Jobber", Said(named));
                Assert.Equal("Kontor_PC", Said(machine));
                Assert.Equal("Settings, 3 vinduer", Said(program));

                count.Text = "4";
                Assert.Equal("Oppgaver, 4", Said(jobs));
                badge.Visibility = Visibility.Collapsed;
                Assert.Equal("Oppgaver", Said(jobs));
                Assert.Equal("Pause", Said(play));
                play.ToolTip = "Play";
                Assert.Equal("Spill", Said(play));
                window.Close();
            });
        }

        // The boxes in Roda's settings said what they held and not what they were for
        [Fact]
        public void A_box_is_named_by_the_words_before_it_in_its_row()
        {
            InNorwegian(() =>
            {
                static StackPanel Row(params UIElement[] parts)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    foreach (UIElement part in parts) row.Children.Add(part);
                    return row;
                }
                static UIElement AtTheRight(UIElement part) { DockPanel.SetDock(part, Dock.Right); return part; }

                ComboBox zone = new(), key = new(), secondKey = new();
                TextBox first = new(), file = new(), named = new();
                AutomationProperties.SetName(named, "Search");
                Window window = Show(
                    Row(new TextBlock { Text = "Time zone" }, zone),
                    Row(new CheckBox { Content = new Label { Content = "Show desktop" } }, key, secondKey),
                    Row(first, new TextBlock { Text = "Time" }),
                    new DockPanel { Children = { new TextBlock { Text = "Files" }, AtTheRight(new TextBlock { Text = "4 kB" }), file } },
                    Row(new TextBlock { Text = "Time zone" }, named));
                Assert.Equal(new[]
                {
                    "Text Tidssone", "ComboBox Tidssone",
                    "CheckBox Vis skrivebordet", "ComboBox Vis skrivebordet", "ComboBox Vis skrivebordet",
                    "Edit ", "Text Klokkeslett",   // the words after a box are the next one's
                    "Text Filer", "Text 4 kB", "Edit Filer",
                    "Text Tidssone", "Edit Søk"
                }, Read(UIElementAutomationPeer.CreatePeerForElement(window)));
                window.Close();
            });
        }

        // WPF says nothing of a tick on a line that a click does not turn on and off
        [Fact]
        public void The_ticked_line_of_several_says_it_is_the_one_in_use()
        {
            InNorwegian(() =>
            {
                MenuItem phone = new() { Header = "Phone", IsChecked = true }, tablet = new() { Header = "Tablet" };
                var size = new MenuItem { Header = "Window size", Items = { phone, tablet } };
                var pin = new MenuItem { Header = "Pin the box", IsCheckable = true, IsChecked = true };
                static string Status(MenuItem line) => UIElementAutomationPeer.CreatePeerForElement(line).GetItemStatus();
                Assert.Equal(new[] { "Valgt", "", "" }, new[] { phone, tablet, size }.Select(Status));

                phone.IsChecked = false;   // a menu that stays, opened again
                tablet.IsChecked = true;
                Assert.Equal(new[] { "", "Valgt", "" }, new[] { phone, tablet, size }.Select(Status));

                Assert.Equal("", Status(pin));   // WPF says on or off itself
                Assert.Equal(ToggleState.On, ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(pin).GetPattern(PatternInterface.Toggle)).ToggleState);
            });
        }

        // WPF put rows of its own around them, named by their class; in Programs a row found again by the next letter was silent
        [Fact]
        public void A_plain_list_is_read_by_what_its_rows_show()
        {
            InNorwegian(() =>
            {
                var found = new ItemsControl
                {
                    ItemsSource = new[] { "Paint", "Notepad" },
                    ItemTemplate = (DataTemplate)XamlReader.Parse(
                        "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Button Content='{Binding}'/></DataTemplate>")
                };
                Window window = Show(found);
                Assert.Equal(new[] { "Button Paint", "Button Notepad" }, Read(UIElementAutomationPeer.CreatePeerForElement(window)));
                window.Close();
            });
        }

        // WPF finds a tab's page by the name of its place in the template. In the settings window that had none, and no page was read
        [Fact]
        public void The_page_of_a_settings_tab_is_read()
        {
            InNorwegian(() =>
            {
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                XElement style = XDocument.Load(System.IO.Path.Combine(LanguageTests.SourceFolder(), "Roda", "SettingsUI.xaml"))
                    .Descendants().Single(e => (string)e.Attribute(x + "Key") == "SettingsTabControl");
                style.ReplaceAttributes(new XAttribute(XNamespace.Xmlns + "x", x), style.Attribute("TargetType"));
                var tabs = new TabControl
                {
                    Style = (Style)XamlReader.Parse(style.ToString()),
                    Items = { new TabItem { Header = "Look", Content = new Button { Content = "Paint" } }, new TabItem { Header = "Clock" } }
                };
                Window window = Show(tabs);
                Assert.Contains("Button Paint", Read(UIElementAutomationPeer.CreatePeerForElement(tabs).GetChildren()[0]));
                window.Close();
            });
        }

        private static string Said(UIElement e) => UIElementAutomationPeer.CreatePeerForElement(e).GetName();

        /// <summary>What a screen reader finds right under an element: the kind and the name of each.</summary>
        private static string[] Read(AutomationPeer parent)
        {
            parent.ResetChildrenCache();
            return parent.GetChildren().Select(c => $"{c.GetAutomationControlType()} {c.GetName()}").ToArray();
        }

        /// <summary>Runs a test on a WPF thread of its own, with Roda's words in Norwegian.</summary>
        private static void InNorwegian(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                string before = AutoTranslate.LanguageShown;
                try
                {
                    AutoTranslate.LanguageShown = "nb_NO";
                    AutoTranslate.Install();
                    AccessibleNames.Install();
                    test();
                }
                catch (Exception ex) { failed = ex; }
                finally { AutoTranslate.LanguageShown = before; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the window test hung");
            Assert.Null(failed);
        }

        /// <summary>Puts the elements in an invisible window, and gives the words and the names time to come.</summary>
        private static Window Show(params UIElement[] elements)
        {
            var panel = new StackPanel();
            foreach (UIElement e in elements) panel.Children.Add(e);
            var window = new Window
            {
                Content = panel, Left = -3000, Top = -3000, Width = 300, Height = 300, ShowActivated = false,
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Opacity = 0, ShowInTaskbar = false
            };
            window.Show();
            Wait();
            return window;
        }

        private static void Wait()
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        /// <summary>The words in a button's tooltip, opened as WPF opens it: in a ToolTip of its own, bound to the button's.</summary>
        private static string TipShownOn(Button button)
        {
            var tip = new ToolTip { PlacementTarget = button, Opacity = 0 };
            tip.SetBinding(ContentControl.ContentProperty, new Binding { Source = button, Path = new PropertyPath(FrameworkElement.ToolTipProperty) });
            tip.IsOpen = true;
            Wait();
            DependencyObject part = tip;
            while (part is not TextBlock) part = VisualTreeHelper.GetChild(part, 0);
            tip.IsOpen = false;
            return ((TextBlock)part).Text;
        }
    }
}
