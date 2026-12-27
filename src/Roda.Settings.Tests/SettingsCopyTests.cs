using System;
using System.Collections.Generic;
using System.IO;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class SampleSettings
    {
        public string Theme { get; set; } = "Default";
        public int Size { get; set; } = 1;
    }

    public sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-settings-tests-" + Guid.NewGuid().ToString("N"));
        public TempDir() { Directory.CreateDirectory(Path); }
        public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
    }

    public class SettingsCopyTests
    {
        [Fact]
        public void Save_writes_the_file_and_the_copy()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "ram", "settings.json");
            string copy = Path.Combine(t.Path, "stick", "ianitorpe", "roda", "settings.json");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy);
            sf.Settings = new SampleSettings { Theme = "Ianitor Light", Size = 3 };

            Assert.True(File.Exists(file));
            Assert.True(File.Exists(copy));
            Assert.Contains("Ianitor Light", File.ReadAllText(copy));
        }

        [Fact]
        public void SaveAgain_takes_a_value_that_was_removed_out_of_the_backups_too()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            string copy = Path.Combine(t.Path, "stick", "settings.json");
            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy);
            sf.Settings = new SampleSettings { Theme = "the-secret-address" };
            sf.Settings = new SampleSettings { Theme = "kept-elsewhere" };
            Assert.Contains("the-secret-address", File.ReadAllText(file + ".bak"));   // the one earlier copy

            sf.SaveAgain();

            Assert.DoesNotContain("the-secret-address", File.ReadAllText(file + ".bak"));
            Assert.DoesNotContain("the-secret-address", File.ReadAllText(copy + ".bak"));
        }

        [Fact]
        public void After_a_reboot_the_copy_wins_over_the_baked_file()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "ram", "settings.json");
            string copy = Path.Combine(t.Path, "stick", "ianitorpe", "roda", "settings.json");

            var first = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy);
            first.Settings = new SampleSettings { Theme = "Ianitor Light", Size = 3 };

            // the reboot: X: is a fresh RAM disk again, holding only the copy the build baked in
            Directory.Delete(Path.Combine(t.Path, "ram"), true);
            Directory.CreateDirectory(Path.Combine(t.Path, "ram"));
            File.WriteAllText(file, "{\"Theme\":\"Ianitor\",\"Size\":1}");

            var second = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy);
            Assert.Equal("Ianitor Light", second.Settings.Theme);
            Assert.Equal(3, second.Settings.Size);
        }

        [Fact]
        public void Without_a_copy_place_the_baked_file_is_read_as_before()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{\"Theme\":\"Ianitor\",\"Size\":2}");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => null);
            Assert.Equal("Ianitor", sf.Settings.Theme);

            var plain = new SettingsFile<SampleSettings>(file, new SampleSettings());
            Assert.Equal(2, plain.Settings.Size);
        }

        [Fact]
        public void A_broken_copy_falls_back_to_its_backup_then_to_the_file()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            string copy = Path.Combine(t.Path, "stick", "settings.json");
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.WriteAllText(file, "{\"Theme\":\"Baked\"}");
            File.WriteAllText(copy, "{ not json");

            Assert.Equal("Baked", new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy).Settings.Theme);

            File.WriteAllText(copy + ".bak", "{\"Theme\":\"FromBak\"}");
            Assert.Equal("FromBak", new SettingsFile<SampleSettings>(file, new SampleSettings(), () => copy).Settings.Theme);
        }

        [Fact]
        public void A_damaged_file_is_kept_aside_and_does_not_take_the_good_backups_place()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{ not json");
            File.WriteAllText(file + ".bak", "{\"Theme\":\"FromBak\"}");

            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings());
            sf.Settings = new SampleSettings { Theme = "Changed" };
            Assert.False(sf.StartedOver);
            Assert.Equal("{ not json", File.ReadAllText(file + ".bad"));
            Assert.Contains("FromBak", File.ReadAllText(file + ".bak"));
        }

        [Fact]
        public void With_file_and_backup_damaged_Roda_starts_over_and_says_so()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            Assert.False(new SettingsFile<SampleSettings>(file, new SampleSettings()).StartedOver);   // the first start ever

            File.WriteAllText(file, "");
            File.WriteAllText(file + ".bak", "{ not json");
            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings());
            Assert.True(sf.StartedOver);
            Assert.True(File.Exists(file + ".bad"));
            Assert.True(File.Exists(file + ".bak.bad"));
        }

        [Fact]
        public void A_copy_place_that_throws_does_not_stop_load_or_save()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            var sf = new SettingsFile<SampleSettings>(file, new SampleSettings(), () => throw new IOException("drive gone"));
            sf.Settings = new SampleSettings { Theme = "X" };
            Assert.True(File.Exists(file));
        }
    }

    public class StickLookupTests
    {
        private static RodaStick.DriveEntry D(string root, DriveType type = DriveType.Removable, bool ready = true)
            => new RodaStick.DriveEntry { Root = root, Type = type, IsReady = ready };

        [Fact]
        public void Finds_the_drive_with_ianitorpe_stick_id()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"E:\ianitorpe\stick.id" };
            var root = RodaStick.FindStickRoot(new[] { D(@"C:\", DriveType.Fixed), D(@"D:\"), D(@"E:\") }, @"X:\Windows\System32", ids.Contains);
            Assert.Equal(@"E:\", root);
            Assert.Equal(@"E:\ianitorpe\roda\settings.json", RodaStick.SettingsCopyFor(root));
        }

        [Fact]
        public void Never_the_system_drive_network_cd_or_unready_drive()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                @"X:\ianitorpe\stick.id", @"N:\ianitorpe\stick.id", @"R:\ianitorpe\stick.id", @"U:\ianitorpe\stick.id"
            };
            var drives = new[] { D(@"X:\", DriveType.Fixed), D(@"N:\", DriveType.Network), D(@"R:\", DriveType.CDRom), D(@"U:\", ready: false) };
            Assert.Null(RodaStick.FindStickRoot(drives, @"X:\Windows\System32", ids.Contains));
        }

        [Fact]
        public void C_comes_last_and_w11ppi_stick_id_counts()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\ianitorpe\stick.id", @"F:\w11ppi\stick.id" };
            var root = RodaStick.FindStickRoot(new[] { D(@"C:\", DriveType.Fixed), D(@"F:\") }, @"X:\Windows\System32", ids.Contains);
            Assert.Equal(@"F:\", root);
        }
    }
}
