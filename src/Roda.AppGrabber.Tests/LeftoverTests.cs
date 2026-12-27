// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0.
// What an uninstalled program left behind: what is offered and what never is, and that what goes to the quarantine comes back
// as it was. The folders are in the system temp folder and the keys under HKCU\Software, named RodaLeftoverTests; each test removes its
// own. Nothing else on the PC is read or changed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class LeftoverTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _keys = @"HKCU\Software\RodaLeftoverTests\" + Guid.NewGuid().ToString("N");
        private readonly LeftoverPlaces _places;
        private readonly Quarantine _quarantine;

        public LeftoverTests()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-leftovers-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            _dir = LeftoverPlaces.RealPath(dir);
            Folder(@"Roaming");
            Folder(@"Shared");
            _places = new LeftoverPlaces
            {
                Folders = new LeftoverRoot[] { new(Dir("Roaming"), false), new(Dir("Shared"), true) },
                Keys = new LeftoverRoot[] { new(_keys, false) },
                Holders = new[] { Dir("Roaming"), Dir("Shared") },
                Closed = new[] { Dir("Closed") },
            };
            _quarantine = new Quarantine(Dir("Quarantine"));
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
            Registry.CurrentUser.DeleteSubKeyTree(_keys.Substring(5), throwOnMissingSubKey: false);
            using (RegistryKey all = Registry.CurrentUser.OpenSubKey(@"Software\RodaLeftoverTests"))
                if (all == null || all.SubKeyCount > 0) return;
            Registry.CurrentUser.DeleteSubKey(@"Software\RodaLeftoverTests");
        }

        /// <summary>It is done, at the latest after five seconds: another program (a virus scanner) may have a file open that was
        /// made a moment ago, and Windows then moves no folder around it.</summary>
        private static void AssertDone(Func<string> act)
        {
            var waited = Stopwatch.StartNew();
            string refused;
            while ((refused = act()) != null && waited.ElapsedMilliseconds < 5000) System.Threading.Thread.Sleep(100);
            Assert.Null(refused);
        }

        private string Dir(string below) => Path.Combine(_dir, below);

        private string Folder(string below)
        {
            Directory.CreateDirectory(Dir(below));
            File.WriteAllText(Path.Combine(Dir(below), "a file.txt"), "something");
            return Dir(below);
        }

        /// <param name="kind">"/J" for a junction to a folder, "/H" for a second name of a file.</param>
        private static void MakeLink(string kind, string link, string target)
        {
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink {kind} \"{link}\" \"{target}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }

        private RegistryKey Key(string below) => Registry.CurrentUser.CreateSubKey(_keys.Substring(5) + "\\" + below);

        // the program is gone from its folder, as after an uninstall
        private List<Leftover> Find(bool ofUser = false, params OtherProgram[] others) => FindFrom(Dir(@"Programs\Old Player"), ofUser, others);

        private List<Leftover> FindFrom(string home, bool ofUser = false, params OtherProgram[] others)
        {
            var plan = new UninstallPlan
            {
                App = new ApplicationInfo { Name = "Old Player 2.1 (64-bit)", Path = Dir("Old Player.lnk"), Target = Path.Combine(home, "oplay.exe") },
                Kind = UninstallKind.Uninstaller,
                Maker = "Old Media, Inc.",
                Match = new UninstallMatch { Entry = new UninstallEntry { KeyName = "OldPlayer_is1", DisplayName = "Old Player 2.1 (64-bit)", InstallLocation = home, OfUser = ofUser } },
            };
            return new LeftoverSearch(plan, others, _places, Dir("Quarantine")).Find();
        }

        private static OtherProgram Other(string name, string maker = null, params string[] uses) =>
            new OtherProgram(name, LeftoverSearch.NamesOf(name), LeftoverSearch.MakersOf(maker), uses);

        [Fact]
        public void Each_find_says_why_and_how_sure_that_is()
        {
            string byName = Folder(@"Roaming\OldPlayer"), byFile = Folder(@"Roaming\oplay"), byMaker = Folder(@"Shared\Old Media");
            Folder(@"Roaming\Another program");
            string home = Folder(@"Programs\Old Player");
            Key("OldPlayer").Dispose();
            using (RegistryKey k = Key(@"Old Media\Engine")) k.SetValue("InstallDir", home + "\\");
            using (RegistryKey k = Key("Another program")) k.SetValue("LastOpened", home);

            Dictionary<string, Leftover> found = Find().ToDictionary(x => x.Path);

            Assert.Equal(new Dictionary<string, Sureness>
            {
                [byName] = Sureness.VerySure, [home] = Sureness.VerySure, [_keys + @"\OldPlayer"] = Sureness.VerySure,
                [byFile] = Sureness.Sure, [_keys + @"\Old Media\Engine"] = Sureness.Sure,
                [byMaker] = Sureness.NotSure,
            }.OrderBy(x => x.Key), found.ToDictionary(x => x.Key, x => x.Value.Sure).OrderBy(x => x.Key));
            Assert.Equal("one of its values points to the program's folder", found[_keys + @"\Old Media\Engine"].Why);
            Assert.All(found.Values, x => Assert.Null(x.Blocked));
        }

        [Fact]
        public void What_another_installed_program_uses_is_not_offered()
        {
            Folder(@"Roaming\OldPlayer\plugins");
            Folder(@"Shared\Old Media\New Player");
            Key("OldPlayer").Dispose();

            Assert.DoesNotContain(Find(false, Other("New Thing", null, Dir(@"Roaming\OldPlayer\plugins"))), x => x.Path == Dir(@"Roaming\OldPlayer"));   // it holds the other's folder
            Assert.DoesNotContain(Find(false, Other("New Thing", null, Dir("Roaming"))), x => x.Path == Dir(@"Roaming\OldPlayer"));   // it lies in the other's folder
            Assert.DoesNotContain(Find(false, Other("New Player")), x => x.Path == Dir(@"Shared\Old Media"));   // the maker's folder has the other program in it
            Assert.DoesNotContain(Find(false, Other("New Thing", "Old Media")), x => x.Path == Dir(@"Shared\Old Media"));   // the other is of the same maker
            Assert.DoesNotContain(Find(false, Other("Old Player 3.0")), x => x.Path.EndsWith("OldPlayer"));   // another version of the same program
        }

        [Fact]
        public void The_names_of_another_programs_files_and_folders_count_too()
        {
            Folder(@"Roaming\OldPlayer");
            Folder(@"Roaming\Python");

            Assert.Empty(Find(false, LeftoverSearch.OtherOf("Suite", "Suite", null, Array.Empty<string>(), Dir(@"Suite\OldPlayer.exe"))));
            Assert.Empty(Find(false, LeftoverSearch.OtherOf("Suite", "Suite", null, new[] { Dir(@"Suite\Old Player\") })));
            Assert.Equal(Dir(@"Roaming\OldPlayer"), FindFrom(Dir(@"Programs\Python")).Single().Path);   // many programs run on Python: its folder is nobody's in particular
        }

        [Fact]
        public void The_name_of_a_shared_install_folder_is_not_the_programs_name()
        {
            Folder(@"Roaming\Stuff");
            Assert.Empty(FindFrom(Dir("Stuff")));
        }

        [Theory]
        [InlineData(@"Shared\\", null)]         // the root of many programs, written with one \ too many
        [InlineData(@"Closed", null)]
        [InlineData(@"Closed\Below", null)]
        [InlineData(@"", null)]                 // holds the roots
        [InlineData(@"Stuff", Sureness.NotSure)]   // may have other programs in it
        [InlineData(@"Stuff\Old Player", Sureness.Sure)]
        public void A_key_that_points_to_the_install_folder_counts_only_when_the_folder_is_the_programs_own(string home, Sureness? sure)
        {
            using (RegistryKey k = Key("Another program")) k.SetValue("InstallDir", Path.Combine(Dir(home), "x.exe"));
            Assert.Equal(sure, FindFrom(Dir(home)).SingleOrDefault()?.Sure);
        }

        [Fact]
        public void What_another_program_or_account_may_use_is_not_sure()
        {
            Folder(@"Roaming\OldPlayer");
            Folder(@"Shared\OldPlayer");

            Leftover like = Find(false, Other("Old Player Pro")).First(x => x.Path == Dir(@"Roaming\OldPlayer"));
            Assert.Equal((Sureness.NotSure, "Old Player Pro"), (like.Sure, like.WhyName));

            Dictionary<string, Sureness> mine = Find(ofUser: true).ToDictionary(x => x.Path, x => x.Sure);
            Assert.Equal(Sureness.VerySure, mine[Dir(@"Roaming\OldPlayer")]);
            Assert.Equal(Sureness.NotSure, mine[Dir(@"Shared\OldPlayer")]);
        }

        [Fact]
        public void Windows_own_and_the_users_own_folders_are_never_offered()
        {
            // a made-up PC in the test's own folder
            string Known(Environment.SpecialFolder f) => Dir(f == Environment.SpecialFolder.UserProfile ? @"PC\Users\Someone" : @"PC\" + f);
            LeftoverPlaces pc = LeftoverPlaces.From(Known, new[] { Dir("Cloud") });
            string profile = Known(Environment.SpecialFolder.UserProfile);
            var never = new[]
            {
                Known(Environment.SpecialFolder.Windows), Path.Combine(Known(Environment.SpecialFolder.Windows), @"System32\Old Player"),
                Known(Environment.SpecialFolder.ProgramFiles), Known(Environment.SpecialFolder.ProgramFilesX86), Known(Environment.SpecialFolder.CommonApplicationData),
                Known(Environment.SpecialFolder.ApplicationData), Known(Environment.SpecialFolder.LocalApplicationData), Path.Combine(Known(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                Path.Combine(Known(Environment.SpecialFolder.LocalApplicationData), @"Packages\Old Player"), Path.Combine(Known(Environment.SpecialFolder.ApplicationData), @"Microsoft\Old Player"),
                Path.Combine(Known(Environment.SpecialFolder.CommonProgramFiles), "Old Player"), Path.Combine(Known(Environment.SpecialFolder.CommonProgramFilesX86), "Old Player"),
                profile, Path.GetDirectoryName(profile), Path.GetPathRoot(profile), Path.Combine(profile, "Downloads"), Path.Combine(profile, @"OneDrive\Old Player"), Path.Combine(profile, @"Dropbox\Old Player"),
                Path.Combine(Known(Environment.SpecialFolder.MyDocuments), "Old Player"), Path.Combine(Known(Environment.SpecialFolder.DesktopDirectory), "Old Player"),
                Dir("Cloud"), Path.Combine(Dir("Cloud"), "Old Player"), @"\\server\share\Old Player", @"\\?\C:\Old Player",
            };
            Assert.Empty(never.Where(f => !pc.MayNotTake(f, Array.Empty<string>())));

            string[] sharedNames = { "Microsoft", "Microsoft Old Player", "Windows NT", "common files", "Classes", "Policies", "Wow6432Node", "Intel", "Roda" };
            Assert.All(sharedNames, n => Assert.True(LeftoverPlaces.IsSharedName(n), n));
        }

        [Fact]
        public void A_folder_is_compared_by_its_whole_name()
        {
            string folder = Folder("Closed Player");   // begins as the closed folder "Closed" does
            Assert.False(_places.MayNotTake(folder, new[] { Dir("Closed Play") }));
            Assert.True(_places.MayNotTake(Folder(@"Closed\Player"), Array.Empty<string>()));
        }

        [Fact]
        public void A_link_to_another_folder_is_neither_offered_nor_followed()
        {
            string real = Folder("Elsewhere");
            Folder(@"Elsewhere\Old Player");
            string[] links = { @"Roaming\OldPlayer", "Programs" };
            foreach (string link in links) MakeLink("/J", Dir(link), real);
            Assert.True(Directory.Exists(Dir(@"Programs\Old Player")));

            try
            {
                Assert.Empty(Find());
            }
            finally
            {
                foreach (string link in links) Directory.Delete(Dir(link));   // deleting the folders above may not
            }
        }

        [Fact]
        public void A_folder_comes_back_as_it_was()
        {
            string folder = Folder(@"Roaming\Old Media\OldPlayer");
            Folder(@"Roaming\Old Media\OldPlayer\below");
            var made = new DateTime(2020, 2, 3, 4, 5, 6, DateTimeKind.Utc);
            Directory.SetCreationTimeUtc(folder, made);
            Directory.SetLastWriteTimeUtc(folder, made.AddDays(1));

            AssertDone(() => _quarantine.Take(Find().Single()));
            Assert.False(Directory.Exists(folder));
            Directory.Delete(Dir(@"Roaming\Old Media"), true);

            QuarantineItem item = new Quarantine(Dir("Quarantine")).List().Single();   // after a restart
            Assert.Equal(folder, item.Record.From);
            AssertDone(() => _quarantine.PutBack(item));
            Assert.Equal((made, made.AddDays(1)), (Directory.GetCreationTimeUtc(folder), Directory.GetLastWriteTimeUtc(folder)));
            Assert.Equal("something", File.ReadAllText(Path.Combine(folder, "below", "a file.txt")));
            Assert.Empty(Directory.GetFileSystemEntries(Dir("Quarantine")));
        }

        [Fact]
        public void A_folder_in_use_stays_where_it_is()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            using (File.OpenRead(Path.Combine(folder, "a file.txt"))) Assert.NotNull(_quarantine.Take(Find().Single()));
            Assert.True(File.Exists(Path.Combine(folder, "a file.txt")));
            Assert.Empty(Directory.GetFileSystemEntries(Dir("Quarantine")));
        }

        [Fact]
        public void Putting_back_never_writes_over_something_new()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", 5);
            foreach (Leftover x in Find()) AssertDone(() => _quarantine.Take(x));
            Directory.CreateDirectory(folder);
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", 7);

            Assert.All(_quarantine.List(), i => Assert.NotNull(_quarantine.PutBack(i)));

            Assert.Equal(2, _quarantine.List().Count);
            Assert.Empty(Directory.GetFileSystemEntries(folder));
            using (RegistryKey k = Key("OldPlayer")) Assert.Equal(7, k.GetValue("Volume"));
        }

        [Fact]
        public void A_key_comes_back_with_every_type_of_value_and_its_own_rights()
        {
            string path = _keys + @"\OldPlayer";
            string RightsBelow()
            {
                using RegistryKey k = Registry.CurrentUser.OpenSubKey(path.Substring(5) + @"\all gone");
                return k.GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access);
            }
            var below = new KeyTree(new List<KeyValue> { new("deep", 11, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }) }, new Dictionary<string, KeyTree>(), null);
            // types 0 to 11 as Windows numbers them, but 6 (a link), one that Windows has no name for, and texts without their end
            var values = Enumerable.Range(0, 12).Where(t => t != 6).Append(0x20000).Select(t => new KeyValue(t == 1 ? "" : "of type " + t, t, new byte[] { 65, 0 })).Append(new KeyValue("empty", 1, Array.Empty<byte>())).ToList();
            string me = WindowsIdentity.GetCurrent().User.Value;
            new KeyTree(values, new Dictionary<string, KeyTree> { ["a/b"] = below, ["all gone"] = below }, $"D:P(A;CI;KA;;;{me})(A;CI;KR;;;WD)").Write(path);
            KeyTree before = KeyTree.Read(path);
            Assert.Equal(13, before.Values.Count);
            Assert.Contains("WD", before.Access);
            string rightsBelow = RightsBelow();
            Assert.Contains("WD", rightsBelow);   // it has them from the key above it

            AssertDone(() => _quarantine.Take(Find().Single()));
            Assert.Null(KeyTree.Read(path));

            // as after a putting back that was cut off: a part of it is there already
            using (RegistryKey k = Key(@"OldPlayer\a/b")) k.SetValue("deep", BitConverter.ToInt64(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }), RegistryValueKind.QWord);
            AssertDone(() => _quarantine.PutBack(_quarantine.List().Single()));
            KeyTree after = KeyTree.Read(path);
            Assert.True(after.IsSameAs(before));
            Assert.Equal(before.Access, after.Access);
            Assert.Equal(rightsBelow, RightsBelow());
            Assert.Empty(_quarantine.List());
        }

        [Fact]
        public void A_key_directly_under_Software_goes_and_comes_back()
        {
            string path = @"HKCU\Software\RodaLeftoverTests-" + Guid.NewGuid().ToString("N");
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(path.Substring(5) + @"\below")) k.SetValue("Volume", 5);
                KeyTree before = KeyTree.Read(path);

                AssertDone(() => _quarantine.Take(new Leftover("Old Player", path, true, Sureness.VerySure, "same name as the program")));
                Assert.Null(KeyTree.Read(path));

                AssertDone(() => _quarantine.PutBack(_quarantine.List().Single()));
                Assert.True(KeyTree.Read(path).IsSameAs(before));
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(path.Substring(5), throwOnMissingSubKey: false);
            }
        }

        [Theory]
        [InlineData(5, true)]
        [InlineData(7, false)]   // written by someone else meanwhile
        public void After_a_deletion_that_stopped_the_record_goes_only_when_the_key_is_whole(int volume, bool whole)
        {
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", 5);
            Key(@"OldPlayer\below").Dispose();
            KeyTree before = KeyTree.Read(_keys + @"\OldPlayer");
            AssertDone(() => _quarantine.Take(Find().Single()));
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", volume);   // what the deletion left

            Assert.NotNull(Quarantine.MakeWhole(_quarantine.List().Single().Folder, _keys + @"\OldPlayer", before));

            Assert.Equal(whole, KeyTree.Read(_keys + @"\OldPlayer").IsSameAs(before));
            List<QuarantineItem> kept = _quarantine.List();
            if (whole) Assert.Empty(kept);
            else Assert.True(kept.Single().Record.Key.IsSameAs(before));
        }

        [Fact]
        public void What_has_a_damaged_record_is_still_listed()
        {
            Folder(@"Roaming\OldPlayer");
            AssertDone(() => _quarantine.Take(Find().Single()));
            string item = Directory.GetDirectories(Dir("Quarantine")).Single();
            File.WriteAllText(Path.Combine(item, "record.json"), "{");

            Assert.Equal(new QuarantineItem(item, null), _quarantine.List().Single());
        }

        [Fact]
        public void A_key_record_with_a_place_that_is_none_does_not_hide_the_others()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            Key("OldPlayer").Dispose();
            foreach (Leftover x in Find()) AssertDone(() => _quarantine.Take(x));
            string key = _quarantine.List().Single(i => i.Record.Key != null).Folder, record = Path.Combine(key, "record.json");
            File.WriteAllText(record, File.ReadAllText(record).Replace("HKCU", "HKXX"));

            List<QuarantineItem> list = _quarantine.List();

            Assert.Equal(new QuarantineItem(key, null), list.Single(i => i.Record == null));
            AssertDone(() => _quarantine.PutBack(list.Single(i => i.Record != null)));
            Assert.True(Directory.Exists(folder));
        }

        [Fact]
        public void Delete_for_good_takes_one_line_and_nothing_outside_the_quarantine()
        {
            string folder = Folder(@"Roaming\OldPlayer"), elsewhere = Folder("Elsewhere"), file = Path.Combine(elsewhere, "a file.txt");
            MakeLink("/J", Path.Combine(folder, "link"), elsewhere);
            MakeLink("/H", Path.Combine(folder, "second name.txt"), file);
            File.SetAttributes(file, FileAttributes.ReadOnly);   // both its names have the mark
            string locked = Folder(@"Roaming\OldPlayer\locked");
            File.SetAttributes(Path.Combine(locked, "a file.txt"), FileAttributes.ReadOnly | FileAttributes.Hidden);
            File.SetAttributes(locked, FileAttributes.ReadOnly);
            Directory.CreateDirectory(@"\\?\" + Path.Combine(folder, "ends in a dot.", new string('a', 200), new string('b', 200)));
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", 5);
            foreach (Leftover x in Find()) AssertDone(() => _quarantine.Take(x));
            Folder(@"Roaming\OldPlayer");   // the program was installed again
            using (RegistryKey k = Key("OldPlayer")) k.SetValue("Volume", 7);

            try
            {
                AssertDone(() => _quarantine.DeleteForGood(_quarantine.List().Single(i => i.Record.Key == null)));

                Assert.Equal(_keys + @"\OldPlayer", _quarantine.List().Single().Record.From);   // the key of the same uninstall stays
                Assert.Single(Directory.GetDirectories(Dir("Quarantine")));
                Assert.Equal("something", File.ReadAllText(file));
                Assert.True((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0);
            }
            finally
            {
                File.SetAttributes(file, FileAttributes.Normal);   // for the clearing away
            }

            AssertDone(() => _quarantine.DeleteForGood(_quarantine.List().Single()));
            Assert.Empty(Directory.GetFileSystemEntries(Dir("Quarantine")));
            Assert.True(File.Exists(Path.Combine(folder, "a file.txt")));
            using (RegistryKey k = Key("OldPlayer")) Assert.Equal(7, k.GetValue("Volume"));
        }

        [Fact]
        public void The_last_copy_of_a_key_is_not_deleted_when_the_list_said_there_was_another()
        {
            void Make() { using RegistryKey k = Key("OldPlayer"); k.SetValue("Volume", 5); }
            Make();
            AssertDone(() => _quarantine.Take(Find().Single()));
            Make();
            QuarantineItem item = _quarantine.List().Single();
            Assert.True(item.StillThere);
            Registry.CurrentUser.DeleteSubKey(_keys.Substring(5) + @"\OldPlayer");   // while the list is open

            Assert.NotNull(_quarantine.DeleteForGood(item));

            item = _quarantine.List().Single();
            Assert.False(item.StillThere);
            AssertDone(() => _quarantine.PutBack(item));
            using (RegistryKey k = Key("OldPlayer")) Assert.Equal(5, k.GetValue("Volume"));
        }

        [Fact]
        public void Behind_a_link_in_place_of_the_quarantine_nothing_is_touched()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            AssertDone(() => _quarantine.Take(Find().Single()));
            Directory.Move(Dir("Quarantine"), Dir("Elsewhere"));
            MakeLink("/J", Dir("Quarantine"), Dir("Elsewhere"));
            try
            {
                QuarantineItem item = _quarantine.List().Single();
                Assert.NotNull(_quarantine.DeleteForGood(item));
                Assert.NotNull(_quarantine.PutBack(item));
                Assert.False(Directory.Exists(folder));
                Assert.True(File.Exists(Path.Combine(Dir("Elsewhere"), Path.GetFileName(item.Folder), "Folder", "a file.txt")));

                Folder(@"Roaming\OldPlayer");
                Assert.NotNull(_quarantine.Take(Find().Single()));   // it could not be put back from there
                Assert.True(File.Exists(Path.Combine(folder, "a file.txt")));
            }
            finally
            {
                Directory.Delete(Dir("Quarantine"));
            }
        }

        private void AssertRefused(QuarantineItem item)
        {
            Assert.StartsWith("Nothing was deleted", _quarantine.DeleteForGood(item));
            Assert.False(Directory.Exists(Path.Combine(item.Folder, "Deleting")));   // that would take Put back away
        }

        [Fact]
        public void A_folder_in_use_is_not_deleted_and_can_still_be_put_back()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            Folder(@"Roaming\OldPlayer\below");
            AssertDone(() => _quarantine.Take(Find().Single()));
            QuarantineItem item = _quarantine.List().Single();

            using (File.OpenRead(Path.Combine(item.Folder, "Folder", "below", "a file.txt"))) AssertRefused(item);

            Assert.Equal(item, _quarantine.List().Single());
            AssertDone(() => _quarantine.PutBack(item));
            Assert.True(File.Exists(Path.Combine(folder, "a file.txt")));
            Assert.True(File.Exists(Path.Combine(folder, "below", "a file.txt")));
        }

        [Fact]
        public void With_a_running_program_in_it_nothing_is_deleted()
        {
            string folder = Folder(@"Roaming\OldPlayer");
            Folder(@"Roaming\OldPlayer\below");
            File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Path.Combine(folder, "below", "running.exe"));
            AssertDone(() => _quarantine.Take(Find().Single()));
            QuarantineItem item = _quarantine.List().Single();
            string content = Path.Combine(item.Folder, "Folder");

            // it waits for a line that never comes
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(content, "below", "running.exe"), "/q /k") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true }))
            {
                try
                {
                    AssertRefused(item);
                    Assert.False(p.HasExited);
                }
                finally
                {
                    p.Kill();
                    p.WaitForExit();
                }
            }

            Assert.Equal(item, _quarantine.List().Single());
            Assert.Equal(4, Directory.GetFileSystemEntries(content, "*", SearchOption.AllDirectories).Length);
            AssertDone(() => _quarantine.PutBack(item));
        }

        [Fact]
        public void A_deletion_that_stopped_halfway_says_so_and_can_be_finished()
        {
            Folder(@"Roaming\OldPlayer");
            Folder(@"Roaming\OldPlayer\closed to you");
            AssertDone(() => _quarantine.Take(Find().Single()));
            QuarantineItem item = _quarantine.List().Single();
            var closed = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny);
            void Change(string folder, Action<DirectorySecurity> change)
            {
                var at = new DirectoryInfo(Path.Combine(item.Folder, folder, "closed to you"));
                DirectorySecurity rights = at.GetAccessControl();
                change(rights);
                at.SetAccessControl(rights);
            }
            Change("Folder", r => r.AddAccessRule(closed));
            AssertRefused(item);
            Assert.True(File.Exists(Path.Combine(item.Folder, "Folder", "a file.txt")));
            Directory.Move(Path.Combine(item.Folder, "Folder"), Path.Combine(item.Folder, "Deleting"));   // as when Roda is ended on the way

            string said = _quarantine.DeleteForGood(item);
            QuarantineItem left = _quarantine.List().Single();
            Change("Deleting", r => r.RemoveAccessRule(closed));

            Assert.StartsWith("Not all of it could be deleted", said);
            Assert.Equal((true, item.Record), (left.PartGone, left.Record));
            Assert.Equal(new[] { "closed to you" }, Directory.GetFileSystemEntries(Path.Combine(item.Folder, "Deleting")).Select(Path.GetFileName));
            AssertDone(() => _quarantine.DeleteForGood(left));
            Assert.Empty(Directory.GetFileSystemEntries(Dir("Quarantine")));
        }

        [Fact]
        public void A_link_to_another_key_is_neither_offered_nor_followed()
        {
            using (RegistryKey k = Key(@"Elsewhere\below")) k.SetValue("mine", 1);
            string target = $@"\REGISTRY\USER\{WindowsIdentity.GetCurrent().User.Value}\{_keys.Substring(5)}\Elsewhere";
            using RegistryKey parent = Registry.CurrentUser.OpenSubKey(_keys.Substring(5), writable: true);
            const int volatileLink = 1 | 2, all = 0xF003F;   // gone at sign-out, should this test not get to remove it
            Assert.Equal(0, RegCreateKeyExW(parent.Handle, "OldPlayer", 0, null, volatileLink, all, IntPtr.Zero, out SafeRegistryHandle link, out _));
            using (link)
            {
                try
                {
                    byte[] text = System.Text.Encoding.Unicode.GetBytes(target);
                    Assert.Equal(0, RegSetValueExW(link, "SymbolicLinkValue", 0, 6, text, text.Length));
                    using (RegistryKey through = parent.OpenSubKey("OldPlayer")) Assert.Equal(new[] { "below" }, through.GetSubKeyNames());   // the link works

                    Assert.Empty(Find());
                    Assert.Throws<IOException>(() => KeyTree.Read(_keys + @"\OldPlayer"));
                    Assert.Throws<IOException>(() => KeyTree.Read(_keys + @"\OldPlayer\below"));
                }
                finally
                {
                    Assert.Equal(0, NtDeleteKey(link));
                }
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegCreateKeyExW(SafeRegistryHandle key, string name, int reserved, string kind, int options, int rights, IntPtr security, out SafeRegistryHandle made, out int isNew);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegSetValueExW(SafeRegistryHandle key, string name, int reserved, int type, byte[] data, int size);
        [DllImport("ntdll.dll")] private static extern int NtDeleteKey(SafeRegistryHandle key);
    }
}
