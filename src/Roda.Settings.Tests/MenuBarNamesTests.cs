// Roda addition (12 Dec 2026, card 2680A; Erlend: "The setting would have been A, but B is the default"). Guards for the
// setting that shows the names beside the menu bar's five fixed icons: it is off by default, it is in Settings, it
// reaches all five buttons, and it applies at once.
using System;
using System.IO;
using Xunit;

namespace Roda.Settings.Tests
{
    public class MenuBarNamesTests
    {
        private static string Src(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir, Path.Combine(parts)));
        }

        [Fact]
        public void The_names_are_off_by_default_2680A()
        {
            Assert.Contains("private bool _showMenuBarButtonNames = false;", Src("Roda.Common", "Settings.cs"));
        }

        [Fact]
        public void The_setting_is_a_tick_in_Settings_with_Norwegian_2680A()
        {
            string ui = Src("Roda", "SettingsUI.xaml");
            Assert.Contains("IsChecked=\"{Binding Path=ShowMenuBarButtonNames,", ui);
            string text = "Show the names beside the icons on the menu bar (Roda menu, Programs, Places, Machines, Settings)";
            Assert.Contains(text, ui);
            Assert.Contains("\"" + text + "\": \"Vis navnene", Src("Roda.Common", "Localization", "texts.json"));
        }

        [Fact]
        public void All_five_fixed_buttons_take_the_setting_and_change_at_once_2680A()
        {
            string bar = Src("Roda.MenuBar", "MenuBar.Centre.cs");
            Assert.Contains("MakeWheelButton(RodaMenu, \"Roda menu\", names)", bar);
            Assert.Contains("MakeIconButton(ProgramsMenu,", bar);
            Assert.Contains("MakeIconButton(PlacesMenu,", bar);
            Assert.Contains("\"Machines\", IconSets.Machines, names)", bar);
            Assert.Contains("\"Settings\", IconSets.Settings, names)", bar);
            Assert.Contains("nameof(Roda.Common.Settings.ShowMenuBarButtonNames)", bar);
            Assert.Contains("BarIcons.ShowName(button, _settings.ShowMenuBarButtonNames)", bar);
        }

        [Fact]
        public void The_names_are_only_on_the_desktop_build_and_the_tooltip_stays_2680A()
        {
            string icons = Src("Roda.MenuBar", "BarIcons.cs");
            Assert.StartsWith("//", icons);
            Assert.Contains("#if !RODAPE", icons);
            Assert.Contains("item.ToolTip = name;", icons);
            Assert.Contains("AutomationProperties.SetName(item, name);", icons);
        }
    }
}
