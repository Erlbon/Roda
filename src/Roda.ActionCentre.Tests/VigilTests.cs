using System;
using System.IO;
using System.Linq;
using Roda.ActionCentre;
using Roda.Places;
using Spoke.Vigil;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class VigilTests
    {
        [Fact]
        public void StartupDiff_seeds_baseline_without_alerting_then_flags_new_entries_once()
        {
            var diff = new StartupDiff();
            var baseline = new[]
            {
                new StartupEntry { Key = "HKCU\\Run:One=a.exe", Name = "One", Command = "a.exe" },
            };

            Assert.Empty(diff.FindNew(baseline));
            Assert.True(diff.IsSeeded);

            var second = new[]
            {
                new StartupEntry { Key = "HKCU\\Run:One=a.exe", Name = "One", Command = "a.exe" },
                new StartupEntry { Key = "HKCU\\Run:Two=b.exe", Name = "Two", Command = "b.exe" },
            };
            var added = diff.FindNew(second);
            Assert.Single(added);
            Assert.Equal("Two", added[0].Name);

            // Seeing the same entry again does not re-alert.
            Assert.Empty(diff.FindNew(second));
        }

        [Theory]
        [InlineData("\"C:\\Program Files\\App\\app.exe\" --minimized", "C:\\Program Files\\App\\app.exe")]
        [InlineData("C:\\Tools\\helper.exe /tray", "C:\\Tools\\helper.exe")]
        [InlineData("notepad.exe", "notepad.exe")]
        public void StartupDiff_extracts_executable_path(string command, string expected)
        {
            Assert.Equal(expected, StartupDiff.ExtractExecutablePath(command));
        }

        [Fact]
        public void StartupQuarantine_file_disable_and_undo_round_trip()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "roda-vigil-test-" + Guid.NewGuid().ToString("N"));
            string startupDir = Path.Combine(tempRoot, "Startup");
            Directory.CreateDirectory(startupDir);
            string prevData = RodaFolder.DataOverride;
            RodaFolder.DataOverride = Path.Combine(tempRoot, "Data");
            try
            {
                string file = Path.Combine(startupDir, "testapp.lnk");
                File.WriteAllText(file, "stub");
                var entry = new StartupEntry
                {
                    Key = "UserStartup:" + file,
                    Name = "testapp",
                    Location = "User Startup folder",
                    Command = file,
                    IsRegistry = false,
                    FilePath = file,
                };

                Assert.True(StartupQuarantine.TryDisable(entry, out var rec, out var err));
                Assert.Null(err);
                Assert.False(File.Exists(file));
                Assert.True(File.Exists(rec.QuarantineFilePath));

                Assert.True(StartupQuarantine.TryUndo(rec, out var undoErr));
                Assert.Null(undoErr);
                Assert.True(File.Exists(file));
                Assert.False(File.Exists(rec.QuarantineFilePath));
            }
            finally
            {
                RodaFolder.DataOverride = prevData;
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [Fact]
        public void A_clean_and_a_flagged_report_become_alerts()
        {
            var ok = Assert.Single(VigilRunnerBridge.ToAlerts(Report()));
            Assert.Equal(AlertColour.Green, ok.Colour);
            Assert.Equal("This PC looks fine", ok.Title);

            var alerts = VigilRunnerBridge.ToAlerts(Report(
                new Finding("av.none", "Virus protection", Mark.LookAtThis, "No AV", "Turn on Windows Security", null, null),
                new Finding("disk.c", "Storage space", Mark.Suspicious, "C: is almost full", "3 GB free", "C:\\", null)));
            Assert.Equal(3, alerts.Count);
            Assert.Equal(AlertColour.Red, alerts[0].Colour);
            Assert.Contains("1 suspicious", alerts[0].Title);
            Assert.Equal("C: is almost full", alerts[1].Title);      // the suspicious one first
            Assert.Equal(AlertColour.Yellow, alerts[2].Colour);

            // two findings of one check must both stay in the panel
            var roots = VigilRunnerBridge.ToAlerts(Report(
                new Finding("cert.added-root", "Certificates", Mark.LookAtThis, "Root A", "why", "path\\A", null),
                new Finding("cert.added-root", "Certificates", Mark.LookAtThis, "Root B", "why", "path\\B", null)));
            Assert.Equal(3, roots.Select(a => a.Key).Distinct().Count());
        }

        private static VigilReport Report(params Finding[] findings) =>
            new VigilReport("live", "this PC", DateTimeOffset.Now, Array.Empty<string>(), findings);
    }
}
