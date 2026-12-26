using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // 11 Dec 2026: Roda's mouse cursors. One's own cursors must always come back, so most of these are about that.
    public class CursorSetsTests
    {
        private const string Folder = @"C:\Roda\Cursors";

        // The owner's own: "Windows Black", with an empty hand and two values that name %SystemRoot%
        private static List<CursorValue> Own() => CursorSets.Names.Select(n => new CursorValue
        {
            Name = n,
            Kind = n == CursorSets.SchemeSource ? "DWord" : n == "Pin" || n == "Person" ? "ExpandString" : "String",
            Value = n == "" ? "Windows Black" : n == CursorSets.SchemeSource ? "2" : n == "Hand" ? "" : $@"%SystemRoot%\cursors\{n}_r.cur"
        }).ToList();

        private static List<CursorValue> Roda(int set = 0, bool dark = true, string folder = Folder) =>
            CursorSets.ValuesFor(CursorSets.All[set], dark, folder);

        private static string SourceFolder([CallerFilePath] string here = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "Roda", "Cursors"));

        [Fact]
        public void Every_file_of_every_set_is_there()
        {
            foreach (CursorSet set in CursorSets.All)
                foreach (bool dark in new[] { true, false })
                    foreach (CursorValue v in CursorSets.ValuesFor(set, dark, SourceFolder()).Where(v => v.Kind == "String" && v.Name != ""))
                        Assert.True(File.Exists(v.Value), v.Value);
        }

        [Fact]
        public void A_set_writes_every_value_that_is_kept_and_no_other()
        {
            Assert.Equal(19, CursorSets.Names.Count);
            Assert.Equal(CursorSets.Names.OrderBy(n => n), Roda().Select(v => v.Name).OrderBy(n => n));
        }

        [Fact]
        public void The_sets_have_their_own_keys_and_files()
        {
            Assert.Equal(4, CursorSets.All.Select(s => s.Key).Distinct().Count());
            Assert.Equal(@"C:\Roda\Cursors\AmberBody-Dark\WheelDrop-Arrow.cur", CursorSets.FileFor(CursorSets.Find("WheelDrop-AmberBody"), true, "Arrow", Folder));
            Assert.Equal(@"C:\Roda\Cursors\AmberBorder-Light\Wait.ani", CursorSets.FileFor(CursorSets.Find("FatArrow-AmberBorder"), false, "Wait", Folder));
            Assert.Null(CursorSets.Find(null));
            Assert.Null(CursorSets.Find("Darts"));
        }

        [Fact]
        public void What_was_kept_comes_back_exactly()
        {
            var own = Own();
            own.Single(v => v.Name == "Person").Kind = "";
            own.Single(v => v.Name == "Person").Value = null;
            var back = CursorSets.ParseBefore(CursorSets.BeforeText(own));
            Assert.Equal(own.Select(v => (v.Name, v.Kind, v.Value)), back.Select(v => (v.Name, v.Kind, v.Value)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("null")]
        [InlineData("[null]")]
        [InlineData("[{\"Name\":\"Arrow\",\"Kind\":\"String\",\"Value\":\"x\"}]")]
        public void A_damaged_text_is_not_used(string text) => Assert.Null(CursorSets.ParseBefore(text));

        [Fact]
        public void A_value_outside_the_list_or_of_an_odd_kind_is_not_used()
        {
            var extra = Own();
            extra.Add(new CursorValue { Name = "CursorBaseSize", Kind = "DWord", Value = "999" });
            Assert.Null(CursorSets.ParseBefore(CursorSets.BeforeText(extra)));
            var odd = Own();
            odd[3].Kind = "Binary";
            Assert.Null(CursorSets.ParseBefore(CursorSets.BeforeText(odd)));
            var number = Own();
            number.Single(v => v.Kind == "DWord").Value = "two";
            Assert.Null(CursorSets.ParseBefore(CursorSets.BeforeText(number)));
        }

        [Fact]
        public void The_first_pick_keeps_ones_own() =>
            Assert.Equal(CursorStep.KeepAndUse, CursorSets.Plan(Own(), Roda(), kept: false, picked: true));

        [Fact]
        public void Another_set_or_theme_or_a_moved_Roda_never_keeps_Rodas_own()
        {
            Assert.Equal(CursorStep.Use, CursorSets.Plan(Roda(), Roda(2), kept: true, picked: true));
            Assert.Equal(CursorStep.Use, CursorSets.Plan(Roda(dark: true), Roda(dark: false), kept: true, picked: false));
            Assert.Equal(CursorStep.Use, CursorSets.Plan(Roda(folder: @"D:\Old\Cursors"), Roda(), kept: true, picked: false));
            Assert.Equal(CursorStep.Use, CursorSets.Plan(Roda(1), Roda(0), kept: false, picked: true));
        }

        [Fact]
        public void Nothing_to_do_is_nothing()
        {
            Assert.Equal(CursorStep.Nothing, CursorSets.Plan(Roda(), Roda(), kept: true, picked: false));
            Assert.Equal(CursorStep.Nothing, CursorSets.Plan(Own(), null, kept: false, picked: false));
            Assert.Equal(CursorStep.Nothing, CursorSets.Plan(Own(), null, kept: false, picked: true));
        }

        [Fact]
        public void Turning_them_off_puts_ones_own_back()
        {
            Assert.Equal(CursorStep.PutBack, CursorSets.Plan(Roda(), null, kept: true, picked: true));
            Assert.Equal(CursorStep.PutBack, CursorSets.Plan(Roda(), null, kept: false, picked: true));
        }

        [Fact]
        public void Cursors_picked_in_Windows_since_are_left_alone()
        {
            Assert.Equal(CursorStep.LetGo, CursorSets.Plan(Own(), Roda(), kept: true, picked: false));
            Assert.Equal(CursorStep.LetGo, CursorSets.Plan(Own(), null, kept: true, picked: true));
            Assert.Equal(CursorStep.KeepAndUse, CursorSets.Plan(Own(), Roda(), kept: true, picked: true));
        }

        [Fact]
        public void All_four_sets_are_known_as_Rodas()
        {
            for (int i = 0; i < 4; i++)
            {
                Assert.True(CursorSets.AreRodas(Roda(i, true)));
                Assert.True(CursorSets.AreRodas(Roda(i, false)));
            }
            Assert.False(CursorSets.AreRodas(Own()));
            Assert.False(CursorSets.AreRodas(new List<CursorValue>()));
        }
    }
}
