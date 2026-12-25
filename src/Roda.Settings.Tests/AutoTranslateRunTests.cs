// Roda addition (10 Dec 2026, worklist W1). The run-time translation of plain texts (AutoTranslate) hung on WPF's Loaded
// event, which WPF raises only on elements that have a Loaded handler of their own. A plain TextBlock never got it, so
// "Settings", "Show desktop" and "Window list" stayed English while the bound texts were Norwegian. This test puts real
// elements in a real (invisible, off-screen) window and reads what they show.
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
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
            Exception failed = null;
            var thread = new Thread(() =>
            {
                string before = AutoTranslate.LanguageShown;
                try
                {
                    AutoTranslate.LanguageShown = "nb_NO";
                    AutoTranslate.Install();
                    AccessibleNames.Install();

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
                    var panel = new StackPanel();
                    foreach (UIElement e in new UIElement[] { text, menu, textButton, drawingButton, list }) panel.Children.Add(e);
                    var window = new Window
                    {
                        Content = panel, Left = -3000, Top = -3000, Width = 300, Height = 300, ShowActivated = false,
                        WindowStyle = WindowStyle.None, AllowsTransparency = true, Opacity = 0, ShowInTaskbar = false
                    };
                    window.Show();
                    var frame = new DispatcherFrame();
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                    timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
                    timer.Start();
                    Dispatcher.PushFrame(frame);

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
                }
                catch (Exception ex) { failed = ex; }
                finally { AutoTranslate.LanguageShown = before; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the window test hung");
            Assert.Null(failed);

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
    }
}
