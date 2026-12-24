using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>
    /// 12 Dec 2026: a style must target the type of the style it is based on, or one derived from it. RodaMenuInnerBorderStyle moved to
    /// DecoBorder (2722, 2723) while the tray balloon's style, based on it, still targeted Border; WPF threw on every
    /// layout of the menu bar and Roda 0.4.871 crashed in a loop. The build cannot see this; this test can.
    /// </summary>
    public class StyleBasedOnTests
    {
        private static readonly Regex StyleTag = new Regex(@"<Style\b([^>]*)>", RegexOptions.Singleline);
        private static readonly Regex Key = new Regex(@"x:Key=""([^""]+)""");
        private static readonly Regex Target = new Regex(@"TargetType=""([^""]+)""");
        private static readonly Regex BasedOn = new Regex(@"BasedOn=""\{(?:StaticResource|DynamicResource)\s+(?:ResourceKey=)?([^}\s]+)\s*\}""");

        private static string SrcDir()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return dir;
        }

        /// <summary>"{x:Type deco:DecoBorder}" and "deco:DecoBorder" are the same type.</summary>
        private static string Normalize(string type)
        {
            string t = type.Trim();
            if (t.StartsWith("{x:Type", StringComparison.Ordinal)) t = t.Substring(7).TrimEnd('}').Trim();
            return t;
        }

        /// <summary>WPF takes a ListViewItem's style based on a ListBoxItem's, since the one derives from the other.</summary>
        private static bool Derives(string target, string from) => WpfControl(from)?.IsAssignableFrom(WpfControl(target)) == true;

        private static Type WpfControl(string name) => typeof(System.Windows.Controls.ListView).Assembly.GetType("System.Windows.Controls." + name);

        [Fact]
        public void Every_style_targets_the_type_of_the_style_it_is_based_on()
        {
            var styles = new List<(string File, int Line, string Key, string Target, string BasedOn)>();
            foreach (string file in Directory.EnumerateFiles(SrcDir(), "*.xaml", SearchOption.AllDirectories))
            {
                string sep = Path.DirectorySeparatorChar.ToString();
                if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
                string text = File.ReadAllText(file);
                foreach (Match m in StyleTag.Matches(text))
                {
                    string attrs = m.Groups[1].Value;
                    Match k = Key.Match(attrs), t = Target.Match(attrs), b = BasedOn.Match(attrs);
                    styles.Add((file, text.Take(m.Index).Count(c => c == '\n') + 1,
                                k.Success ? k.Groups[1].Value : null,
                                t.Success ? Normalize(t.Groups[1].Value) : null,
                                b.Success ? b.Groups[1].Value : null));
                }
            }
            ILookup<string, (string File, int Line, string Key, string Target, string BasedOn)> byKey =
                styles.Where(s => s.Key != null).ToLookup(s => s.Key);

            var wrong = new List<string>();
            foreach (var s in styles.Where(s => s.BasedOn != null && s.Target != null))
                foreach (var b in byKey[s.BasedOn].Where(b => b.Target != null && b.Target != s.Target && !Derives(s.Target, b.Target)))
                    wrong.Add($"{Path.GetFileName(s.File)}:{s.Line} {s.Key ?? "(no key)"} targets {s.Target}, " +
                              $"but {b.Key} ({Path.GetFileName(b.File)}:{b.Line}) targets {b.Target}");

            Assert.True(wrong.Count == 0, "Styles based on a style of another type (WPF throws when it reads them):\n" + string.Join("\n", wrong));
        }
    }
}
