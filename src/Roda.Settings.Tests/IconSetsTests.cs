// Roda addition (12 Dec 2026): which file a chosen icon set is read from, and that the thin set draws every named icon.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class IconSetsTests
    {
        [Fact]
        public void The_built_in_set_a_missing_set_and_a_path_for_a_name_give_no_file()
        {
            string[] nowhere = { Path.Combine(Path.GetTempPath(), "roda-no-such-folder") };
            foreach (string set in new[] { null, "", IconSets.Thin, "thin", IconSets.Colour, "Nothing", @"..\Secret", "a/b" })
                Assert.Null(IconSets.FileFor(set, nowhere));
        }

        [Fact]
        public void A_set_is_read_from_the_first_place_that_has_it()
        {
            string root = Path.Combine(Path.GetTempPath(), "roda-iconsets-" + Guid.NewGuid().ToString("N"));
            try
            {
                string first = Path.Combine(root, "one"), second = Path.Combine(root, "two");
                Directory.CreateDirectory(Path.Combine(second, IconSets.Folder));
                string file = Path.Combine(second, IconSets.Folder, "Lamps.xaml");
                File.WriteAllText(file, "<ResourceDictionary />");
                Assert.Equal(file, IconSets.FileFor("Lamps", new[] { first, second }));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Fact]
        public void The_thin_set_draws_every_named_icon()
        {
            string xaml = File.ReadAllText(Path.Combine(SourceRoot(), "Roda.Common", "Icons", "Thin.xaml"));
            var names = typeof(IconSets).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.Name != nameof(IconSets.Thin) && f.Name != nameof(IconSets.Colour) && f.Name != nameof(IconSets.Folder))
                .Select(f => (string)f.GetRawConstantValue()).ToList();
            Assert.NotEmpty(names);
            foreach (string name in names) Assert.Contains($"x:Key=\"{IconSets.Key(name)}\"", xaml);
        }

        [Fact]
        public void The_coloured_set_draws_every_named_icon()
        {
            string xaml = File.ReadAllText(Path.Combine(SourceRoot(), "Roda.Common", "Icons", "Colour.xaml"));
            foreach (string name in new[] { IconSets.Programs, IconSets.Places, IconSets.Machines, IconSets.Settings,
                IconSets.Sleep, IconSets.SignOut, IconSets.Restart, IconSets.ShutDown, IconSets.LightDark, IconSets.LightDarkBar, IconSets.PowerRail, IconSets.PowerPlan })
                Assert.Contains($"x:Key=\"{IconSets.Key(name)}\"", xaml);
        }

        private static string SourceRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Roda.sln"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Roda.sln not found");
        }
    }
}
