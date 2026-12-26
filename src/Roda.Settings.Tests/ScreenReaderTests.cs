// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Roda.Settings.Tests
{
    public class ScreenReaderTests
    {
        private const string Ticked = "CheckBox|RadioButton|ToggleButton";

        /// <summary>A screen reader's own toggle changes only the tick and raises no Click. What a switch, a choice, a tick box or a
        /// menu line with a tick does must hang on Checked and Unchecked (a menu line: MenuTick.OnTick), or nothing happens.</summary>
        [Fact]
        public void Nothing_with_a_tick_does_its_work_on_Click()
        {
            string src = BarTextsTests.SourceFolder();
            List<string> files = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'))
                .Where(f => (f.EndsWith(".xaml") || f.EndsWith(".cs")) && !Regex.IsMatch(f, "/(obj|bin)/|Tests/")).ToList();
            string Text(string file) => File.ReadAllText(Path.Combine(src, file));
            static string Folder(string file) => Path.GetDirectoryName(file);

            var wrong = new List<string>();
            var named = new HashSet<(string Folder, string Name)>();   // in XAML; the code beside it may hook them up
            foreach (string file in files.Where(f => f.EndsWith(".xaml")))
                foreach (Match tag in Regex.Matches(Text(file), $"<({Ticked}|MenuItem(?=[^>]*\\sIsCheckable=\"True\"))\\b[^>]*>"))
                {
                    if (Regex.Match(tag.Value, "\\sClick=\"(\\w+)") is { Success: true } click) wrong.Add($"{file}: {click.Groups[1].Value}");
                    if (Regex.Match(tag.Value, "\\b(?:x:)?Name=\"(\\w+)") is { Success: true } name) named.Add((Folder(file), name.Groups[1].Value));
                }
            foreach (string file in files.Where(f => f.EndsWith(".cs")))
            {
                string text = Text(file);
                foreach (Match click in Regex.Matches(text, "\\b(\\w+)\\.Click \\+="))
                {
                    string name = click.Groups[1].Value;
                    Match made = Regex.Matches(text.Substring(0, click.Index), $"\\b{name}\\s*=\\s*new ([\\w.]+)([^;]*)").LastOrDefault();
                    bool ticked = made == null ? named.Contains((Folder(file), name))
                        : Regex.IsMatch(made.Groups[1].Value, $"\\b({Ticked})$") || made.Groups[2].Value.Contains("IsCheckable = true");
                    if (ticked) wrong.Add($"{file}: {click.Value}");
                }
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        /// <summary>A page has no DataContext for a moment when a settings card takes it over, and a tick bound to that goes off there. With work on
        /// Unchecked this switched "A desktop for each screen" off as its card opened: such a tick is bound with a Source of its own.</summary>
        [Fact]
        public void A_tick_with_work_on_it_is_not_bound_to_the_DataContext()
        {
            Assert.Empty(from file in Directory.EnumerateFiles(BarTextsTests.SourceFolder(), "*.xaml", SearchOption.AllDirectories)
                         where !Regex.IsMatch(file, "[\\\\/](obj|bin)[\\\\/]")
                         from Match tag in Regex.Matches(File.ReadAllText(file), $"<({Ticked})\\b[^>]*>")
                         where Regex.IsMatch(tag.Value, "\\s(Checked|Unchecked)=\"") && Regex.IsMatch(tag.Value, "\\sIsChecked=\"\\{Binding(?![^\"]*\\bSource=)")
                         select $"{Path.GetFileName(file)}: {tag.Value}");
        }
    }
}
