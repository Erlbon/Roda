// Roda addition (7 Dec 2026, 2041C-2048A): the Settings menu's page list, its search line, its hide rule and its pins.
using System;
using System.Linq;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.WindowsSettings;
using Xunit;

namespace Roda.Settings.Tests
{
    [Collection("Language shown")]   // the search reads the names on the screen too
    public class WindowsSettingsMenuTests : IDisposable
    {
        private readonly string _before = AutoTranslate.LanguageShown;

        public WindowsSettingsMenuTests() => AutoTranslate.LanguageShown = "en_US";

        public void Dispose() => AutoTranslate.LanguageShown = _before;

        private static readonly string[] Categories =
        {
            "Home", "System", "Bluetooth & devices", "Network & internet", "Personalisation", "Apps", "Accounts",
            "Time & language", "Gaming", "Accessibility", "Privacy & security", "Windows Update",
        };

        // ---- the page list (2041C, 2042B, 2051A) ----

        [Fact]
        public void TopLevel_isWindowsTwelveCategoriesInOrder_thenControlPanelAndTools()
        {
            var names = WindowsSettingsPages.All.Select(p => p.Name).ToArray();
            Assert.Equal(Categories.Concat(new[] { "Control Panel", "Windows tools" }).ToArray(), names);
        }

        [Fact]
        public void EveryCategory_hasAGlyph_andPagesBelowHaveNone()
        {
            foreach (var cat in WindowsSettingsPages.All.Take(12))
            {
                Assert.False(string.IsNullOrEmpty(cat.Glyph), cat.Name);
                Assert.All(WindowsSettingsPages.Flatten(cat.Children), p => Assert.Null(p.Glyph));
            }
        }

        [Fact]
        public void EveryCategoryButHome_hasPages()
        {
            Assert.Empty(WindowsSettingsPages.All[0].Children);
            Assert.All(WindowsSettingsPages.All.Skip(1).Take(11), c => Assert.NotEmpty(c.Children));
        }

        [Fact]
        public void Ids_areUnique()
        {
            var ids = WindowsSettingsPages.Flatten(WindowsSettingsPages.All).Select(p => p.Id.ToLowerInvariant()).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }

        [Fact]
        public void Pages_openWithMsSettingsLinks_groupsOpenNothing()
        {
            foreach (var p in WindowsSettingsPages.Flatten(WindowsSettingsPages.All.Take(12)))
            {
                if (p.Kind == SettingsPageKind.Group) Assert.Null(p.Target);
                else Assert.StartsWith("ms-settings:", p.Target);
            }
        }

        [Theory]
        // links Microsoft's list marks removed or deprecated for Windows 11 are left out
        [InlineData("ms-settings:tabletmode")]
        [InlineData("ms-settings:backup")]
        [InlineData("ms-settings:defaultbrowsersettings")]
        [InlineData("ms-settings:privacy-backgroundapps")]
        [InlineData("ms-settings:gaming-trueplay")]
        [InlineData("ms-settings:phone")]
        [InlineData("ms-settings:personalization-glance")]
        public void RemovedOrDeprecatedLinks_areNotListed(string link)
        {
            Assert.DoesNotContain(WindowsSettingsPages.Flatten(WindowsSettingsPages.All), p => p.Target == link);
        }

        [Fact]
        public void ThirdLevel_displayHoldsNightLightHdrAndGraphics()
        {
            var display = WindowsSettingsPages.Find("display");
            Assert.Equal("System", display.Parent.Name);
            Assert.Equal(new[] { "Night light", "HDR", "Graphics" }, display.Children.Take(3).Select(c => c.Name).ToArray());
            Assert.Equal("System, Display", WindowsSettingsPages.Find("nightlight").Path);
            AutoTranslate.LanguageShown = "nb_NO";   // a search result shows both in one language
            Assert.Equal("Nattlys", WindowsSettingsPages.Find("nightlight").ShownName);
            Assert.Equal("System, Skjerm", WindowsSettingsPages.Find("nightlight").Path);
        }

        [Fact]
        public void ReadLines_belongToControlPanel_andDoNotNeedWindowsSettings()
        {
            Assert.True(WindowsSettingsPages.Find("display").NeedsWindowsSettings);
            var cp = new SettingsPage { Id = "controlpanel-test", Name = "CP", Kind = SettingsPageKind.ControlPanel };
            WindowsSettingsPages.Fill(cp, new[]
            {
                new SettingsPage { Id = "cp:b", Name = "Sound", Kind = SettingsPageKind.ControlPanelApplet },
                new SettingsPage { Id = "cp:a", Name = "Mouse", Kind = SettingsPageKind.ControlPanelApplet },
            });
            Assert.Equal(new[] { "Mouse", "Sound" }, cp.Children.Select(c => c.Name).ToArray());   // A to Z (2045A)
            Assert.Same(cp, cp.Children[0].Parent);
            Assert.False(cp.Children[0].NeedsWindowsSettings);
            Assert.True(cp.HasChildren);
        }

        // ---- the hide rule (2044A) ----

        [Fact]
        public void UnknownParts_showEveryPage()
        {
            var battery = WindowsSettingsPages.Find("batterysaver");
            Assert.True(PcParts.Unknown.Shows(battery));
        }

        [Fact]
        public void KnownMissingPart_hidesItsPages_andAPartPresentShowsThem()
        {
            var battery = WindowsSettingsPages.Find("batterysaver");
            var wifi = WindowsSettingsPages.Find("network-wifi");
            var desktop = new PcParts(PcPart.Battery | PcPart.WiFi, PcPart.WiFi);
            Assert.False(desktop.Shows(battery));
            Assert.True(desktop.Shows(wifi));
            Assert.True(desktop.Shows(WindowsSettingsPages.Find("display")));
        }

        [Fact]
        public void Visible_leavesOutHiddenPagesFromASubmenu()
        {
            var devices = WindowsSettingsPages.Find("devices");
            var noBluetoothNoTouchpad = new PcParts(PcPart.Bluetooth | PcPart.Touchpad, PcPart.None);
            var names = SettingsMenuRules.Visible(devices.Children, noBluetoothNoTouchpad).Select(p => p.Name).ToList();
            Assert.DoesNotContain("Bluetooth", names);
            Assert.DoesNotContain("Touchpad", names);
            Assert.Contains("Mouse", names);
        }

        [Fact]
        public void Visible_leavesOutAGroupWhosePagesAreAllHidden()
        {
            var g = new SettingsPage { Id = "g", Name = "G", Kind = SettingsPageKind.Group };
            WindowsSettingsPages.Fill(g, new[] { new SettingsPage { Id = "x", Name = "X", Needs = PcPart.Pen } });
            Assert.Empty(SettingsMenuRules.Visible(new[] { g }, new PcParts(PcPart.Pen, PcPart.None)));
            Assert.Single(SettingsMenuRules.Visible(new[] { g }, PcParts.Unknown));
        }

        // ---- the search line (2043C) ----

        [Fact]
        public void Search_byName_putsNamesStartingWithTheTextFirst()
        {
            var hits = SettingsMenuRules.Search(WindowsSettingsPages.All, "night", PcParts.Unknown);
            Assert.Equal("Night light", hits[0].Page.Name);
        }

        // 24 Dec 2026: a Norwegian Roda shows "Lyd", and typing it found nothing
        [Fact]
        public void Search_findsAPageByTheNameOnTheScreen_andStillByItsEnglishName()
        {
            AutoTranslate.LanguageShown = "nb_NO";
            Assert.Equal("Sound", SettingsMenuRules.Search(WindowsSettingsPages.All, "lyd", PcParts.Unknown)[0].Page.Name);
            Assert.Equal("Sound", SettingsMenuRules.Search(WindowsSettingsPages.All, "sound", PcParts.Unknown)[0].Page.Name);
        }

        [Fact]
        public void Search_byRodasExtraWords()
        {
            var hits = SettingsMenuRules.Search(WindowsSettingsPages.All, "dark mode", PcParts.Unknown);
            Assert.Contains(hits, h => h.Page.Name == "Colours");
            hits = SettingsMenuRules.Search(WindowsSettingsPages.All, "wallpaper", PcParts.Unknown);
            Assert.Equal("Background", hits[0].Page.Name);
        }

        [Fact]
        public void Search_everyWordMustMatch_andCaseDoesNotMatter()
        {
            var hits = SettingsMenuRules.Search(WindowsSettingsPages.All, "WINDOWS UPDATE history", PcParts.Unknown);
            Assert.Equal("Update history", hits[0].Page.Name);
            Assert.Empty(SettingsMenuRules.Search(WindowsSettingsPages.All, "night zebra", PcParts.Unknown));
        }

        [Fact]
        public void Search_leavesOutGroupsAndHiddenPages_andEmptyTextFindsNothing()
        {
            Assert.Empty(SettingsMenuRules.Search(WindowsSettingsPages.All, "   ", PcParts.Unknown));
            var hits = SettingsMenuRules.Search(WindowsSettingsPages.All, "app permissions", PcParts.Unknown);
            Assert.DoesNotContain(hits, h => h.Page.Kind == SettingsPageKind.Group);
            var noBattery = new PcParts(PcPart.Battery, PcPart.None);
            Assert.DoesNotContain(SettingsMenuRules.Search(WindowsSettingsPages.All, "battery", noBattery),
                h => h.Page.Needs == PcPart.Battery);
            Assert.Contains(SettingsMenuRules.Search(WindowsSettingsPages.All, "battery", PcParts.Unknown),
                h => h.Page.Name == "Battery saver");
        }

        [Fact]
        public void Search_findsLinesReadFromWindowsOnceFilled()
        {
            var tools = new SettingsPage { Id = "t", Name = "Windows tools", Kind = SettingsPageKind.WindowsTools };
            WindowsSettingsPages.Fill(tools, new[] { new SettingsPage { Id = "tool:services", Name = "Services", Target = "services.msc", Kind = SettingsPageKind.WindowsTool } });
            var hits = SettingsMenuRules.Search(new[] { tools }, "serv", PcParts.Unknown);
            Assert.Equal("Services", hits.Single().Page.Name);
        }

        [Fact]
        public void Search_stopsAtMax()
        {
            Assert.Equal(5, SettingsMenuRules.Search(WindowsSettingsPages.All, "s", PcParts.Unknown, max: 5).Count);
        }

        // ---- the blocks (3002A, 3080A, 3085B) ----

        [Fact]
        public void Boxes_areTheElevenCategoriesInWindowsOrder_withoutHomeControlPanelOrTools()
        {
            var names = SettingsMenuRules.BoxCategories(WindowsSettingsPages.All, PcParts.Unknown).Select(p => p.Name).ToArray();
            Assert.Equal(Categories.Skip(1).ToArray(), names);
        }

        [Fact]
        public void OnlyTheFourCategoriesWithAPageOfTheirOwn_getAnOverviewLine()
        {
            var withOverview = SettingsMenuRules.BoxCategories(WindowsSettingsPages.All, PcParts.Unknown)
                .Where(SettingsMenuRules.HasOverview).Select(p => p.Name).ToArray();
            Assert.Equal(new[] { "Network & internet", "Personalisation", "Privacy & security", "Windows Update" }, withOverview);
        }

        [Fact]
        public void Folding_isRememberedByCategoryId_andAFoldedBoxOpensAgainOnTheSecondClick()
        {
            var s = new Roda.Common.Settings();
            Assert.Empty(s.SettingsMenuFolded);
            string[] folded = SettingsMenuRules.Toggle(s.SettingsMenuFolded, "privacy");
            Assert.True(SettingsMenuRules.IsListed(folded, "Privacy"));
            Assert.False(SettingsMenuRules.IsListed(folded, "system"));
            Assert.Empty(SettingsMenuRules.Toggle(folded, "PRIVACY"));
        }

        [Fact]
        public void TheToggle_goesUserExpertNone_andEachLevelHidesFromWhoItShould()
        {
            string[] expert = new string[0], never = new string[0];
            RowLevel Step()
            {
                RowLevel next = SettingsMenuRules.Next(SettingsMenuRules.LevelOf(expert, never, "system"));
                (expert, never) = SettingsMenuRules.SetLevel(expert, never, "system", next);
                return SettingsMenuRules.LevelOf(expert, never, "system");
            }

            RowLevel level = Step();
            Assert.Equal(RowLevel.Expert, level);
            Assert.False(SettingsMenuRules.IsShown(level, expertView: false));
            Assert.True(SettingsMenuRules.IsShown(level, expertView: true));

            level = Step();
            Assert.Equal(RowLevel.None, level);
            Assert.False(SettingsMenuRules.IsShown(level, expertView: true));

            Assert.Equal(RowLevel.User, Step());
            Assert.Empty(expert);
            Assert.Empty(never);
        }

        [Fact]
        public void Search_leavesOutWhatIsNeverShown_alsoUnderAHiddenBox()
        {
            SettingsPage display = SettingsMenuRules.Search(WindowsSettingsPages.All, "display", PcParts.Unknown).First().Page;
            var found = SettingsMenuRules.Search(WindowsSettingsPages.All, "display", PcParts.Unknown, never: new[] { display.Parent.Id });
            Assert.DoesNotContain(found, h => h.Page == display);
        }

        [Theory]
        [InlineData(0, 2, 4)]
        [InlineData(1, 1, 1)]
        [InlineData(3, 3, 3)]
        [InlineData(9, 2, 4)]
        public void TheChosenColumns_areExact_andAnythingElseIsAuto(int chosen, int least, int most)
        {
            Assert.Equal((least, most), SettingsMenuRules.ColumnRange(chosen));
        }

        // ---- pins (2047A) and the new install's defaults (2048A) ----

        [Fact]
        public void NewInstall_pinsControlPanelAndWindowsUpdate_andTheyResolve()
        {
            var s = new Roda.Common.Settings();
            Assert.Equal(WindowsSettingsPages.DefaultPins, s.SettingsMenuPins);
            var pinned = SettingsMenuRules.PinnedPages(s.SettingsMenuPins, WindowsSettingsPages.Find, PcParts.Unknown);
            Assert.Equal(new[] { "Control Panel", "Windows Update" }, pinned.Select(p => p.Name).ToArray());
        }

        [Fact]
        public void NewInstall_givesTheOtherScreensTheShortBar_andASavedTickIsKept()
        {
            var s = new Roda.Common.Settings();
            Assert.True(s.EnableMenuBarMultiMon);
            Assert.Equal(MenuBarScreenMode.Short, MenuBarScreenModes.ModeFor(s.MenuBarScreenModes, @"\\.\DISPLAY2", false, s.EnableMenuBarMultiMon));
            var saved = System.Text.Json.JsonSerializer.Deserialize<Roda.Common.Settings>("{\"EnableMenuBarMultiMon\":false}");
            Assert.False(saved.EnableMenuBarMultiMon);
        }

        [Fact]
        public void ExistingInstall_keepsItsSavedRodaMenuList()
        {
            var s = System.Text.Json.JsonSerializer.Deserialize<Roda.Common.Settings>("{\"RodaMenuHidden\":[]}");
            Assert.Empty(s.RodaMenuHidden);
        }

        [Fact]
        public void Pin_addsAtTheEnd_once()
        {
            string[] pins = { "a" };
            pins = SettingsMenuRules.Pin(pins, "b");
            pins = SettingsMenuRules.Pin(pins, "B");
            Assert.Equal(new[] { "a", "b" }, pins);
            Assert.True(SettingsMenuRules.IsPinned(pins, "A"));
        }

        [Fact]
        public void Unpin_removesIt()
        {
            Assert.Equal(new[] { "a", "c" }, SettingsMenuRules.Unpin(new[] { "a", "b", "c" }, "b"));
            Assert.Empty(SettingsMenuRules.Unpin(null, "b"));
        }

        [Theory]
        [InlineData("c", "a", "c,a,b")]
        [InlineData("a", "c", "b,a,c")]
        [InlineData("a", null, "b,c,a")]
        [InlineData("a", "zz", "b,c,a")]
        [InlineData("a", "a", "a,b,c")]
        [InlineData("zz", "a", "a,b,c")]
        public void MoveBefore_dragsAPinIntoPlace(string id, string before, string expected)
        {
            Assert.Equal(expected, string.Join(",", SettingsMenuRules.MoveBefore(new[] { "a", "b", "c" }, id, before)));
        }

        [Theory]
        [InlineData("c", "a", false, "c,a,b")]   // onto the upper half of the first: first
        [InlineData("c", "a", true, "a,c,b")]    // onto the lower half of the first: after it
        [InlineData("a", "c", true, "b,c,a")]    // onto the lower half of the last: last
        [InlineData("a", "c", false, "b,a,c")]
        [InlineData("a", "b", false, "a,b,c")]   // already right above it: no change
        [InlineData("b", "a", true, "a,b,c")]    // already right below it: no change
        [InlineData("a", "a", true, "a,b,c")]    // onto itself
        [InlineData("a", "zz", true, "a,b,c")]   // onto a line that is not pinned
        public void DropPin_putsItAboveOrBelowTheLineItLandsOn(string dragged, string target, bool lowerHalf, string expected)
        {
            Assert.Equal(expected, string.Join(",", SettingsMenuRules.DropPin(new[] { "a", "b", "c" }, dragged, target, lowerHalf)));
        }

        // ---- 881: the Programs search and the search box offer Settings pages ----

        [Fact]
        public void SearchLinks_findsSettingsPagesByName_bestFirst_andStopsAtMax()
        {
            var pages = SettingsMenuRules.SearchLinks(WindowsSettingsPages.All, "night light", PcParts.Unknown, 5);
            Assert.Equal("Night light", pages[0].Name);
            Assert.StartsWith("ms-settings:", pages[0].Target);
            Assert.Equal(3, SettingsMenuRules.SearchLinks(WindowsSettingsPages.All, "s", PcParts.Unknown, 3).Count);
            Assert.Empty(SettingsMenuRules.SearchLinks(WindowsSettingsPages.All, "  ", PcParts.Unknown, 5));
        }

        [Fact]
        public void SearchLinks_leavesOutControlPanelAppletsAndWindowsTools()
        {
            var tools = new SettingsPage { Id = "t", Name = "Windows tools", Kind = SettingsPageKind.WindowsTools };
            WindowsSettingsPages.Fill(tools, new[] { new SettingsPage { Id = "tool:services", Name = "Services", Target = "services.msc", Kind = SettingsPageKind.WindowsTool } });
            Assert.Single(SettingsMenuRules.Search(new[] { tools }, "serv", PcParts.Unknown));
            Assert.Empty(SettingsMenuRules.SearchLinks(new[] { tools }, "serv", PcParts.Unknown, 5));
        }

        [Fact]
        public void PinnedPages_skipUnknownAndHiddenIds_inPinOrder()
        {
            var pins = new[] { "windowsupdate", "gone-applet", "batterysaver", "display" };
            var noBattery = new PcParts(PcPart.Battery, PcPart.None);
            var names = SettingsMenuRules.PinnedPages(pins, WindowsSettingsPages.Find, noBattery).Select(p => p.Name).ToArray();
            Assert.Equal(new[] { "Windows Update", "Display" }, names);
        }
    }
}
