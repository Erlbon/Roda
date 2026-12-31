// Roda addition (10 Dec 2026, the UX review, questions 2590-2595). Small guards for what the owner decided about the look of
// the bars, so a later change does not quietly bring the old look back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Roda.Settings.Tests
{
    public class BarLookTests
    {
        private static string Src(params string[] parts)
        {
            return File.ReadAllText(SrcPath(parts));
        }

        internal static string SrcPath(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return Path.Combine(dir, Path.Combine(parts));
        }

        /// <summary>Roda's own C# files but the tests: the path under src, the file's name and what it says.</summary>
        private static IEnumerable<(string Rel, string Name, string Text)> CodeFiles()
        {
            string root = Path.GetDirectoryName(SrcPath("Roda.sln"));
            foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(root.Length + 1);
                if (!rel.Contains("Tests") && !rel.Contains("\\obj\\") && !rel.Contains("\\bin\\")) yield return (rel, Path.GetFileName(file), File.ReadAllText(file));
            }
        }

        // 21 Dec 2026: "one uniform look and behaviour per class of button". A file that builds a Button in code either styles
        // it (a class of Roda-Look's Buttons.xaml), or builds a window that does (RodaDialogWindow, ButtonLook.Use), or is a
        // Settings page, which sits in SettingsUI's implicit RodaButton style. A new bare window would show Windows' grey box.
        [Fact]
        public void Buttons_built_in_code_get_a_Roda_button_class()
        {
            var settingsPages = new[] { "Settings", "CursorPicker", "FeatureDesktopsPage", "RescuePanel", "KeepRodaQuestion" };   // the last two are Windows Forms
            var styled = new System.Text.RegularExpressions.Regex(@"ButtonLook\.Use|RodaDialogWindow|UseStripStyle|StyleProperty|\bStyle\s*=|\.Style\b");
            var bare = new System.Collections.Generic.List<string>();
            foreach (var (rel, name, text) in CodeFiles())
            {
                if (Array.Exists(settingsPages, p => name.StartsWith(p, StringComparison.Ordinal))) continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"new (Button|ToggleButton)\b") && !styled.IsMatch(text)) bare.Add(rel);
            }
            Assert.True(bare.Count == 0, "Buttons built in code with no Roda button class: " + string.Join(", ", bare));
        }

        // 21 Dec 2026, the same for the input controls (Roda-Look, Inputs.xaml). A file that builds a TextBox, PasswordBox,
        // ComboBox, CheckBox or RadioButton in code names a Roda class for that kind (or the round switch), or builds a
        // window that gives them (RodaDialogWindow, ButtonLook.Use), or is a Settings page. Checked per kind, so a styled
        // switch does not excuse a bare text box beside it.
        [Fact]
        public void Input_controls_built_in_code_get_a_Roda_class()
        {
            string root = Path.GetDirectoryName(SrcPath("Roda.sln"));
            var settingsPages = new[] { "Settings", "CursorPicker", "FeatureDesktopsPage", "BoxColoursPanel", "MachineScreensPanel", "StatusPanelScreenPicker" };
            const string window = @"ButtonLook\.Use|RodaDialogWindow";
            var kinds = new[]
            {
                ("TextBox", window + @"|RodaTextBox|RodaSearchBox|SearchTextBox"),
                ("PasswordBox", window + @"|RodaPasswordBox"),
                ("ComboBox", window + @"|RodaComboBox"),
                ("CheckBox", window + @"|RodaCheckBox|RodaSwitch|SlideSwitch"),
                ("RadioButton", window + @"|RodaRadioButton|SomeTab|ScreenTile"),
            };
            var bare = new System.Collections.Generic.List<string>();
            foreach (var (rel, name, text) in CodeFiles())
            {
                if (Array.Exists(settingsPages, p => name.StartsWith(p, StringComparison.Ordinal))) continue;
                foreach (var (kind, accepted) in kinds)
                    if (System.Text.RegularExpressions.Regex.IsMatch(text, @"new " + kind + @"\b") && !System.Text.RegularExpressions.Regex.IsMatch(text, accepted))
                        bare.Add(rel + " (" + kind + ")");
            }
            var inXaml = new System.Text.RegularExpressions.Regex(@"<(TextBox|PasswordBox|ComboBox|CheckBox|RadioButton)\b[^>]*>");
            foreach (string file in Directory.EnumerateFiles(root, "*.xaml", SearchOption.AllDirectories))
            {
                string rel = file.Substring(root.Length + 1);
                string name = Path.GetFileName(file);
                if (rel.Contains("\\obj\\") || rel.Contains("\\bin\\") || name == "SettingsUI.xaml" || name == "Welcome.xaml") continue;   // the first two carry implicit Roda styles, the last holds the classes
                foreach (System.Text.RegularExpressions.Match m in inXaml.Matches(File.ReadAllText(file)))
                    if (!m.Value.Contains("Style=")) bare.Add(rel + " " + m.Value.Substring(0, Math.Min(50, m.Value.Length)));
            }
            Assert.True(bare.Count == 0, "Input controls with no Roda class: " + string.Join(", ", bare));
        }

        // 24 Dec 2026: a question or a message is RodaMessage. Windows' grey box is left for where Roda's look may not be there:
        // a crash, the rescue panel, the watchdog, changing the Windows shell, and an APK or Garrio opened while Roda is not running.
        [Fact]
        public void Roda_asks_in_its_own_dialog_not_in_Windows_box()
        {
            var windowsBox = new[] { "ApkSignal.cs", "GarrioSignal.cs", "RescuePanel.cs", "RodaApplication.xaml.cs", "ShellSwitch.cs", "Watchdog.cs" };
            string elsewhere = string.Join(", ", CodeFiles().Where(f => f.Text.Contains("MessageBox.Show") && !windowsBox.Contains(f.Name)).Select(f => f.Rel));
            Assert.True(elsewhere == "", "MessageBox.Show (use RodaMessage): " + elsewhere);
        }

        // 24 Dec 2026: the window that moves Roda's folder made an Application with no styles, so it stopped with an error
        [Fact]
        public void A_window_shown_without_the_desktop_gets_Rodas_styles()
        {
            string elsewhere = string.Join(", ", CodeFiles().Where(f => f.Text.Contains("new System.Windows.Application") && f.Name != "WebAppLauncher.cs").Select(f => f.Rel));
            Assert.True(elsewhere == "", "An Application of its own (use WebAppLauncher.OneWindowApplication): " + elsewhere);
        }

        // 24 Dec 2026: Machines and Tasks were missing from "What is where"
        [Fact]
        public void What_is_where_has_a_line_for_every_menu_on_the_left_side()
        {
            string switches = Src("Roda.MenuBar", "MenuBarItemSwitches.cs"), window = Src("Roda", "WhatIsWhere.xaml.cs");
            foreach (string id in Roda.Common.MenuBarItemOrder.Default.TakeWhile(id => id != Roda.Common.MenuBarItemOrder.Tray))
            {
                string name = typeof(Roda.Common.MenuBarItemOrder).GetFields().Single(f => f.IsLiteral && (string)f.GetRawConstantValue() == id).Name;
                Assert.Contains("[MenuBarItemOrder." + name + "] =", switches);
                Assert.Contains("case MenuBarItemOrder." + name + ":", window);
            }
        }

        // 2722 2723 (11 Dec 2026): "Roda deco: 2722: cut · 2723: double lines · 2724: no circles". The bars, menus and
        // the status panel draw their boxes with DecoBorder (cut corners), and the menus' tops and the bars' inner edges
        // carry the double line's second line.
        [Fact]
        public void Boxes_on_the_bars_menus_and_panel_are_cut_and_edges_doubled_2722_2723()
        {
            string theme = Src("Roda", "Themes", "Default.xaml");
            Assert.Contains("<deco:DecoBorder x:Name=\"Border\"", theme);
            Assert.Contains("<deco:DecoBorder x:Name=\"SubMenuBorder\"", theme);
            Assert.Contains("<Style x:Key=\"RodaMenuInnerBorderStyle\"\n           TargetType=\"{x:Type deco:DecoBorder}\">", theme.Replace("\r\n", "\n"));
            Assert.Contains("<Setter Property=\"Rule\"", theme);
            Assert.Contains("Rule=\"{DynamicResource MenuBarBorder}\"", Src("Roda.MenuBar", "MenuBar.xaml"));
            string bar = Src("Roda.Taskbar", "RodaBar.xaml");
            Assert.Contains("Rule=\"{DynamicResource RodaBarLine}\"", bar);
            Assert.DoesNotContain("<Border x:Name=\"bd\"", bar);
            Assert.Contains("class AccessibleBorder : DecoBorder", Src("Roda.Taskbar", "AccessibleBorder.cs"));
            string panel = Src("Roda.ActionCentre", "PanelWindow.xaml");
            Assert.DoesNotContain("<Border x:Name=\"bd\"", panel);
            Assert.Contains("<Border x:Name=\"track\"", panel);   // the switch stays round
        }

        // 23 Dec 2026: RodaSegment's own padding (12 a side) left 4 DIP of a 30 DIP button, so the clock card's icons were cut.
        [Fact]
        public void The_clock_cards_icon_buttons_leave_room_for_their_icon()
        {
            var buttons = System.Text.RegularExpressions.Regex.Matches(Src("Roda.ActionCentre", "PanelWindow.xaml"), "<Button [^>]*RodaSegment[^>]* Width=\"30\"[^>]*>");
            Assert.Equal(5, buttons.Count);
            foreach (System.Text.RegularExpressions.Match m in buttons) Assert.Contains("Padding=\"0\"", m.Value);
        }

        // 2720 2721 (11 Dec 2026): Roda's typeface is Jost, for text and titles. The owner: "2720: Jost · 2721: same as text".
        [Fact]
        public void Rodas_typeface_is_Jost_and_ships_with_Roda_2720()
        {
            string theme = Src("Roda", "Themes", "Default.xaml");
            Assert.Contains("<FontFamily x:Key=\"GlobalFontFamily\">pack://application:,,,/Roda.Common;component/Fonts/#Jost,", theme);
            Assert.Contains("<FontFamily x:Key=\"DialogFontFamily\">pack://application:,,,/Roda.Common;component/Fonts/#Jost,", theme);
            Assert.DoesNotContain("Calibri", Src("Roda.Taskbar", "RodaBar.xaml"));
        }

        // 2725 (11 Dec 2026): text at 11 px and below is in Atkinson Hyperlegible Next. The owner: "2725: Atkinson
        // Hyperlegible Next". Fails if the font goes missing, or a small text in the bars, menus or panel drops it.
        [Fact]
        public void Small_text_is_in_Atkinson_Hyperlegible_Next_2725()
        {
            Assert.Contains("<FontFamily x:Key=\"SmallFontFamily\">pack://application:,,,/Roda.Common;component/Fonts/#Atkinson Hyperlegible Next,", Src("Roda", "Themes", "Default.xaml"));

            // Text made in code: until 24 Dec 2026 all three names gave Windows' own fonts instead.
            _ = System.Windows.Application.Current;   // wakes the class that makes pack: addresses work; without it this passes only after certain other tests
            static string Face(System.Windows.Media.FontFamily family)
            {
                new System.Windows.Media.Typeface(family, System.Windows.FontStyles.Normal, System.Windows.FontWeights.Normal, System.Windows.FontStretches.Normal)
                    .TryGetGlyphTypeface(out var face);
                return face.FamilyNames[System.Globalization.CultureInfo.GetCultureInfo("en-US")];
            }
            Assert.Equal("Atkinson Hyperlegible Next", Face(Roda.Common.RodaFonts.Small));
            Assert.Equal("Jost", Face(Roda.Common.RodaFonts.Text));
            Assert.Equal("Atkinson Hyperlegible Mono", Face(Roda.Common.RodaFonts.Mono));

            // Every text of the smallest size in these files names the small face on the same element.
            var small = new System.Text.RegularExpressions.Regex("<TextBlock[^>]*FontSize=\"\\{DynamicResource SmallFontSize\\}\"[^>]*>");
            foreach (var file in new[] { new[] { "Roda.Taskbar", "RodaBar.xaml" }, new[] { "Roda.ActionCentre", "PanelWindow.xaml" }, new[] { "Roda.MenuBar", "ProgramsMenu.xaml" } })
                foreach (System.Text.RegularExpressions.Match m in small.Matches(Src(file)))
                    Assert.True(m.Value.Contains("SmallFontFamily"), file[1] + ": " + m.Value);
        }

        // 4337A (25 Dec 2026): 24 hand-written text sizes became six steps, kept in RodaFonts.
        [Fact]
        public void Text_sizes_are_the_shared_steps_4337A()
        {
            string[] drawings = { "PocketCalculator.xaml", "WatchFaces.cs", "PanelWindow.Timers.cs" };   // a real calculator's keys, a watch's date, the timer's big digits
            var byHand = new System.Text.RegularExpressions.Regex("\\bFontSize\\s*=\\s*\"?\\s*[0-9]|Property=\"FontSize\"\\s*Value=\"[0-9]|FontSizeProperty,\\s*[0-9]");
            foreach (string file in Directory.EnumerateFiles(SrcPath(), "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".xaml") || f.EndsWith(".cs")))
            {
                string[] parts = file.Split(Path.DirectorySeparatorChar);
                if (parts.Contains("obj") || parts.Contains("bin") || parts.Any(p => p.EndsWith(".Tests")) || drawings.Contains(parts[^1])) continue;
                Assert.False(byHand.IsMatch(File.ReadAllText(file)), file + ": use a size from RodaFonts, or its key in Default.xaml");
            }
        }

        [Fact]
        public void The_window_bar_has_no_italics_2595A()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            Assert.DoesNotContain("Italic", xaml);   // a minimised window is dimmed, never slanted
        }

        [Fact]
        public void The_window_count_is_not_orange_2593B()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            int at = xaml.IndexOf("x:Name=\"txtCount\"", StringComparison.Ordinal);
            Assert.True(at > 0);
            string tag = xaml.Substring(at, xaml.IndexOf("/>", at, StringComparison.Ordinal) - at);
            Assert.DoesNotContain("RodaBarAmber", tag);
        }

        [Fact]
        public void The_Roda_wheel_on_the_menu_bar_is_not_orange_2593A()
        {
            string cs = Src("Roda.MenuBar", "BarIcons.cs");
            int at = cs.IndexOf("public static void MakeWheelButton", StringComparison.Ordinal);
            Assert.True(at > 0, "the wheel button");
            string body = cs.Substring(at, cs.IndexOf("StyleButton(", at, StringComparison.Ordinal) - at);
            Assert.Contains("new WheelMark(\"RodaIconInk\")", body);   // the bar's text colour (2593A, 10 Dec 2026), black enamel on brass (4339A)
        }

        [Fact]
        public void The_close_cross_on_a_window_button_shows_only_on_hover_or_when_active_2591A()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            int at = xaml.IndexOf("x:Name=\"close\" AutomationProperties.Name=\"Close window\" Margin=\"4,0,0,0\"", StringComparison.Ordinal);
            Assert.True(at > 0, "the entry's close button");
            string button = xaml.Substring(at, xaml.IndexOf("</Button>", at, StringComparison.Ordinal) - at);
            Assert.Contains("Value=\"Collapsed\"", button);
            Assert.Contains("IsMouseOver", button);
            Assert.Contains("Value=\"Active\"", button);
        }

        // Roda addition (11 Dec 2026). The owner: "it only took the folders, but not the system menus ... When hovering, they
        // should have depth". The flat buttons follow a new template (a theme loaded again) and are raised on hover.
        [Fact]
        public void Flat_buttons_stay_flat_after_a_theme_reload_and_are_raised_on_hover_2590A()
        {
            string cs = Src("Roda.Common", "FlatMenuButton.cs");
            Assert.Contains("SetBinding(WatchedTemplateProperty", cs);
            Assert.DoesNotContain("\"MenuHeaderHoverBackground\"", cs);   // the old flat hover fill
            // 16 Dec 2026 (3280D): the colours of every state are IconFrame's, and a theme that sets none gets raised and pushed in
            Assert.Contains("IconFrame.Attach(item", cs);
            string frame = Src("Roda.Common", "IconFrame.cs");
            Assert.Contains("\"MenuHeaderButtonRaised\"", frame);
            Assert.Contains("\"MenuHeaderButtonSunken\"", frame);
        }

        // The owner, 12 Dec 2026, closing cards 2790-2799: "build the thin set". Today's icons keep their drawings and get
        // one thin line, in the desktop build; RodaPE keeps the lines it had.
        [Fact]
        public void The_bar_and_panel_icons_take_the_thin_line()
        {
            Assert.Equal(1.1, Roda.Common.IconLine.Width);
            Assert.Equal(1.1, Roda.Common.IconLine.For(1.9));
            Assert.Equal(1.1, Roda.Common.StatusIcons.StrokeThickness);
            string cs = Src("Roda.MenuBar", "BarIcons.cs");
            // drawn on 16, shown 1.2 times as large, on whole pixels: the thin set's own line style says so
            string thin = Src("Roda.Common", "Icons", "Thin.xaml");
            Assert.Contains("common:IconLine.DrawnAt\" Value=\"1.2\"", thin);
            Assert.DoesNotContain("new ScaleTransform(1.4, 1.4)", cs);   // the enlargement that blurred
            foreach (string file in new[] { "Clock.xaml", "KeyboardLayoutMenu.xaml", "NetworkMenu.xaml", "ActionCenter.xaml", "ScreenGrabMenu.xaml", "Search.xaml", "Volume.xaml" })
                Assert.Contains("deco:IconLine.Thin=\"True\"", Src("Roda.MenuBarExtensions", file));
            Assert.Contains("<Setter Property=\"deco:IconLine.Thin\" Value=\"True\" />", Src("Roda.ActionCentre", "EdgePanelStyles.xaml"));
            Assert.Contains("<Setter Property=\"deco:IconLine.Thin\" Value=\"True\" />", Src("Roda.Taskbar", "RodaBar.xaml"));
            Assert.Contains("#if RODAPE", Src("Roda.Common", "IconLine.cs"));   // RodaPE keeps its own bars
        }

        // The owner, 11 Dec 2026: "the first flat version had no distance between the icons. It gave me the choice of box or
        // bad. There needs to be a minimum width". Flat buttons keep their room; what does not fit folds into ».
        [Fact]
        public void Flat_icon_buttons_keep_a_minimum_width_and_gap()
        {
            Assert.True(Roda.Common.BarLayout.IconButtonWidth >= 36, "each icon button at least 36 DIP wide");
            Assert.True(Roda.Common.BarLayout.IconButtonGap >= 10, "at least 10 DIP between two buttons");
            string cs = Src("Roda.MenuBar", "BarIcons.cs");
            Assert.Contains("item.MinWidth = BarLayout.IconButtonWidth", cs);
            Assert.Contains("new Thickness(BarLayout.IconButtonGap / 2, 2, BarLayout.IconButtonGap / 2, 2)", cs);
        }

        [Theory]
        [InlineData("Default.xaml")]
        [InlineData("Light.xaml")]
        [InlineData("Glass.xaml")]
        [InlineData("Metal Light.xaml")]
        [InlineData("Metal Dark.xaml")]
        public void Every_theme_has_its_own_raised_and_pushed_in_button(string theme)
        {
            string xaml = Src("Roda", "Themes", theme);
            Assert.Contains("x:Key=\"MenuHeaderButtonRaised\"", xaml);
            Assert.Contains("x:Key=\"MenuHeaderButtonSunken\"", xaml);
        }

        // 4452A: Roda-Look has a copy of the colours the Spokes draw with, for a PC without Roda. The themes stay the source.
        [Theory]
        [InlineData("MetalLight.xaml", "Metal Light.xaml")]
        [InlineData("Dark.xaml", "Default.xaml")]
        public void The_Spokes_colours_are_the_themes(string shared, string theme)
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            Dictionary<string, string> Brushes(string file) => XDocument.Load(file).Root.Elements().Where(e => e.Name.LocalName.EndsWith("Brush"))
                .ToDictionary(e => (string)e.Attribute(x + "Key"), e => string.Join(" ", e.DescendantsAndSelf().Select(d => d.Name.LocalName + " " +
                    string.Join(" ", d.Attributes().Where(a => a.Name != x + "Key").OrderBy(a => a.Name.LocalName).Select(a => a.Name.LocalName + "=" + a.Value)))));

            var roda = Brushes(SrcPath("Roda", "Themes", theme));
            var spokes = Brushes(SrcPath("..", "Roda-Look", shared));
            Assert.Equal(new[] { "LevelWarn", "PaneLine", "PaneMetal", "WindowMetal", "{x:Static SystemColors.ControlBrushKey}" }, spokes.Keys.Where(k => !roda.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal));
            Assert.All(spokes.Where(s => roda.ContainsKey(s.Key)), s => Assert.Equal((s.Key, roda[s.Key]), (s.Key, s.Value)));
        }
    }
}
