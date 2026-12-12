using System;
using System.Collections.Generic;
using System.IO;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>Card 2824: the start's guards, and a settings file that reads as nothing.</summary>
    public class StartStepsTests
    {
        [Fact]
        public void An_optional_part_that_fails_is_left_off_and_the_start_goes_on()
        {
            var reported = new List<string>();
            var steps = new StartSteps((part, ex) => reported.Add(part + ": " + ex.Message));
            bool barsOpened = false;

            Assert.False(steps.Optional("the desktop", () => throw new InvalidOperationException("broken wallpaper")));
            steps.Core("the bars", () => barsOpened = true);

            Assert.True(barsOpened);
            Assert.Equal(new[] { "the desktop" }, steps.LeftOff);
            Assert.Equal(new[] { "the desktop: broken wallpaper" }, reported);
        }

        [Fact]
        public void An_optional_part_that_starts_is_not_listed()
        {
            var steps = new StartSteps();
            Assert.True(steps.Optional("the desktop", () => { }));
            Assert.Empty(steps.LeftOff);
        }

        [Fact]
        public void A_core_part_that_fails_stops_the_start_and_names_the_part()
        {
            var reported = new List<string>();
            var steps = new StartSteps((part, ex) => reported.Add(part));
            var cause = new InvalidOperationException("no screen");

            var ex = Assert.Throws<CorePartFailedException>(() => steps.Core("the bars", () => throw cause));

            Assert.Equal("the bars", ex.Part);
            Assert.Same(cause, ex.InnerException);
            Assert.Equal(new[] { "the bars" }, reported);
            Assert.Empty(steps.LeftOff);
        }

        [Fact]
        public void A_core_failure_inside_an_optional_step_is_not_swallowed()
        {
            var steps = new StartSteps();
            Assert.Throws<CorePartFailedException>(() =>
                steps.Optional("outer", () => steps.Core("inner", () => throw new Exception("x"))));
            Assert.Empty(steps.LeftOff);
        }

        [Fact]
        public void A_log_that_throws_does_not_stop_the_start()
        {
            var steps = new StartSteps((part, ex) => throw new IOException("log full"));
            Assert.False(steps.Optional("the desktop", () => throw new Exception("x")));
            Assert.Throws<CorePartFailedException>(() => steps.Core("the bars", () => throw new Exception("y")));
        }
    }

    public class SettingsFileNothingTests
    {
        [Theory]
        [InlineData("null")]
        [InlineData("  null\r\n")]
        public void A_file_that_reads_as_nothing_gives_the_defaults(string content)
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, content);

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings { Theme = "Default", Size = 7 });

            Assert.NotNull(sf.Settings);
            Assert.Equal(7, sf.Settings.Size);
        }

        [Fact]
        public void A_file_that_reads_as_nothing_falls_back_to_the_backup()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "null");
            File.WriteAllText(file + ".bak", "{\"Theme\":\"Metal Light\",\"Size\":4}");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings());

            Assert.Equal("Metal Light", sf.Settings.Theme);
            Assert.Equal(4, sf.Settings.Size);
        }

        [Fact]
        public void A_backup_that_reads_as_nothing_gives_the_defaults()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{ not json");
            File.WriteAllText(file + ".bak", "null");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings { Size = 9 });

            Assert.NotNull(sf.Settings);
            Assert.Equal(9, sf.Settings.Size);
        }

        [Fact]
        public void A_copy_that_reads_as_nothing_falls_through_to_the_file()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "ram", "settings.json");
            string copy = Path.Combine(t.Path, "stick", "settings.json");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.WriteAllText(copy, "null");
            File.WriteAllText(file, "{\"Theme\":\"Dark\",\"Size\":2}");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy);

            Assert.Equal("Dark", sf.Settings.Theme);
        }
    }
}
