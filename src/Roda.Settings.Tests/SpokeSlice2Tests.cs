// Roda addition (11 Dec 2026, Spoke Manager second slice: 2625B 2627A 2673A 2674A 2675A 2677A): the Spokes' registry
// records and where Roda finds a Spoke, the uninstaller's list, and the signature check. The registry and the trust call
// are behind interfaces, so nothing here touches the real registry or needs signed files. Every file these tests write
// is in a folder of their own under the system's temp folder, deleted afterwards.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>HKCU\Software\Spokes in memory.</summary>
    internal sealed class FakeSpokeRegistry : ISpokeRegistry
    {
        public readonly Dictionary<string, SpokeRecord> Keys = new Dictionary<string, SpokeRecord>(StringComparer.OrdinalIgnoreCase);
        public SpokeRecord Read(string name) => Keys.TryGetValue(name, out var r) ? r : null;
        public void Write(string name, SpokeRecord record) => Keys[name] = record;
        public void Delete(string name) => Keys.Remove(name);
    }

    /// <summary>The trust call, answering from a table by file name (no entry: not signed).</summary>
    internal sealed class FakeSignatureCheck : ISignatureCheck
    {
        public readonly Dictionary<string, string> Signers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Asked = new List<string>();
        public SignatureInfo Check(string file)
        {
            Asked.Add(Path.GetFileName(file));
            return Signers.TryGetValue(Path.GetFileName(file), out var s) ? new SignatureInfo { Trusted = true, Signer = s } : new SignatureInfo { Trusted = false };
        }
    }

    public sealed class SpokeRecordTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-spoke-tests-" + Guid.NewGuid().ToString("N"));

        public SpokeRecordTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private static PartEntry Vigil => new PartEntry
        {
            Id = "vigil", Name = "Spoke-Vigil", Kind = PartKind.Spoke, Repository = "Erlbon/Spoke-Vigil", Asset = "*.zip",
            Folder = "programs:Spoke-Vigil", Check = "vigil.exe",
        };

        private static PartEntry Qemu => new PartEntry
        {
            Id = "qemu", Name = "Roda's QEMU", Kind = PartKind.Program, Repository = "Erlbon/qemu", Asset = "*win64*.zip",
            Folder = "drive:QEMU", Check = "qemu-system-x86_64.exe",
        };

        private static PartEntry Wallpapers => new PartEntry
        {
            Id = "wallpapers", Name = "Roda's wallpapers", Kind = PartKind.Roda, Repository = "Erlbon/Roda", Asset = "Roda-wallpapers*.zip",
            Folder = "roda:Wallpapers", Check = "wallpapers.json",
        };

        private string Folder(string name, string checkFile = null)
        {
            string f = Path.Combine(_dir, name);
            Directory.CreateDirectory(f);
            if (checkFile != null) File.WriteAllText(Path.Combine(f, checkFile), "x");
            return f;
        }

        [Fact]
        public void A_Spokes_record_name_is_its_folder_name_after_Spoke()
        {
            Assert.Equal("Vigil", SpokeRecords.NameOf(Vigil));
            Assert.Null(SpokeRecords.NameOf(Qemu));          // only Spokes have records (2673A)
            Assert.Null(SpokeRecords.NameOf(Wallpapers));
            Assert.Null(SpokeRecords.NameOf(null));
        }

        [Fact]
        public void A_Spoke_is_found_by_its_record_first()
        {
            var reg = new FakeSpokeRegistry();
            string elsewhere = Folder("Elsewhere", "vigil.exe");
            string own = Folder("Spoke-Vigil");                     // empty: not there
            reg.Write("Vigil", new SpokeRecord { Folder = elsewhere, Version = "1.2.0", PutBy = "Roda" });
            var place = SpokeRecords.Locate(Vigil, own, reg);
            Assert.True(place.There);
            Assert.Equal(elsewhere, place.Folder);
            Assert.False(place.OwnSetup);
        }

        [Fact]
        public void A_Spoke_its_own_setup_put_there_counts_as_installed_but_is_its_setups()
        {
            var reg = new FakeSpokeRegistry();
            string own = Folder("Spoke-Vigil", "vigil.exe");
            reg.Write("Vigil", new SpokeRecord { Folder = own, Version = "2.0.0", PutBy = "Spoke-Vigil setup" });
            var place = SpokeRecords.Locate(Vigil, own, reg);
            Assert.True(place.There);
            Assert.True(place.OwnSetup);
            Assert.Equal("2.0.0", place.OwnVersion);

            // a newer release is out: still no update and no Remove, the version its setup recorded is shown (2625B)
            var lookup = new PartLookup
            {
                Release = new GitHubRelease { Tag = "v3.0.0", Version = new Version(3, 0, 0), Repository = "Erlbon/Spoke-Vigil" },
                File = new ReleaseFile { Name = "vigil.zip", Size = 10 },
            };
            var state = PartRules.StateOf(Vigil, null, place.There, lookup, new Version(0, 4, 800), readOnly: false, place.OwnSetup, place.OwnVersion);
            Assert.Equal(PartStatus.Installed, state.Status);
            Assert.True(state.OwnSetup);
            Assert.Equal(new Version(2, 0, 0), state.Installed);
            Assert.False(state.CanUpdate);
            Assert.False(state.CanRemove);
            Assert.False(state.CanAdd);
        }

        [Fact]
        public void A_program_the_person_installed_with_its_setup_counts_as_installed_until_Rodas_own_copy_is_there()
        {
            var dossier = new PartEntry { Id = "dossier", Name = "Dossier", Kind = PartKind.Program, Folder = "drive:Dossier", Check = "dossier.exe" };
            string theirs = Folder("Programs-Dossier", "dossier.exe"), rodas = Path.Combine(_dir, "Dossier");
            var place = SpokeRecords.Locate(dossier, rodas, new FakeSpokeRegistry(), setupFolder: theirs);
            Assert.True(place.There);
            Assert.True(place.OwnSetup);
            Assert.Equal(theirs, place.Folder);

            Folder("Dossier", "dossier.exe");
            place = SpokeRecords.Locate(dossier, rodas, new FakeSpokeRegistry(), setupFolder: theirs);
            Assert.False(place.OwnSetup);
            Assert.Equal(rodas, place.Folder);
        }

        [Theory]
        [InlineData(null, "0.1.0.1", true)]         // a new or offline PC
        [InlineData("0.1.0.2", "0.1.0.1", false)]   // updated from the Spokes page
        [InlineData("0.1.0.1", "0.1.0.1", false)]
        [InlineData("0.1.0.1", "0.1.0.2", true)]    // then an update of Roda carried a newer one
        public void The_newer_of_a_Spoke_and_Rodas_starting_copy_is_used(string own, string carried, bool usesCarried)
        {
            string roda = Folder("System", "vigil.exe");
            string folder = Folder("Spoke-Vigil", own != null ? "vigil.exe" : null);
            var place = SpokeRecords.OrCarried(Vigil, new PartPlace { Folder = folder, There = own != null }, roda,
                exe => new Version(exe.StartsWith(roda) ? carried : own));
            Assert.True(place.There);
            Assert.Equal(usesCarried ? roda : folder, place.Folder);
            Assert.Equal(usesCarried ? new Version(carried) : null, place.Carried);
        }

        [Theory]
        [InlineData(true, false, false)]   // a Spoke that Roda carries takes its full file...
        [InlineData(true, true, true)]     // ...until the shared .NET is there for another one
        [InlineData(false, false, true)]   // the others bring it along
        public void A_Spoke_that_Roda_carries_never_brings_the_shared_DotNet_by_itself(bool carried, bool dotNetIsThere, bool small) =>
            Assert.Equal(small, SpokeRecords.MayShare(Vigil, dotNetIsThere, Folder("System", carried ? "vigil.exe" : null)));

        [Fact]
        public void The_starting_copy_is_offered_an_update_but_never_Remove()
        {
            var lookup = new PartLookup
            {
                Release = new GitHubRelease { Tag = "v0.1.0.2", Version = ReleaseRules.VersionFromAnyTag("v0.1.0.2"), Repository = "Erlbon/Spoke-Vigil" },
                File = new ReleaseFile { Name = "vigil.zip", Size = 10 },
                Fits = true,
            };
            var state = PartRules.StateOf(Vigil, new InstalledPart { Version = "0.1.0.1", Tag = "v0.1.0.1" }, true, lookup, new Version(0, 4, 1600),
                readOnly: false, ownSetup: false, ownVersion: null, carried: true);
            Assert.True(state.CanUpdate);
            Assert.False(state.CanRemove);   // its folder is Roda's own
        }

        [Fact]
        public void Without_a_record_a_Spoke_is_found_in_its_own_folder()
        {
            var reg = new FakeSpokeRegistry();
            string own = Folder("Spoke-Vigil", "vigil.exe");
            var place = SpokeRecords.Locate(Vigil, own, reg);
            Assert.True(place.There);
            Assert.Equal(own, place.Folder);
            Assert.False(place.OwnSetup);
        }

        [Fact]
        public void A_record_naming_a_folder_without_the_Spoke_falls_back_to_its_own_folder()
        {
            var reg = new FakeSpokeRegistry();
            string own = Folder("Spoke-Vigil", "vigil.exe");
            reg.Write("Vigil", new SpokeRecord { Folder = Path.Combine(_dir, "Gone"), Version = "1.0.0", PutBy = "Roda" });
            var place = SpokeRecords.Locate(Vigil, own, reg);
            Assert.True(place.There);
            Assert.Equal(own, place.Folder);

            reg.Write("Vigil", new SpokeRecord { Folder = "relative\\path", Version = "1.0.0", PutBy = "Roda" });
            Assert.Equal(own, SpokeRecords.Locate(Vigil, own, reg).Folder);   // only a full path is followed
        }

        [Fact]
        public void A_Spoke_in_the_old_place_is_still_found_2771B()
        {
            var reg = new FakeSpokeRegistry();
            string now = Folder("Vigil");                            // the Roda folder's Spokes\Vigil: empty
            string old = Folder("Spoke-Vigil", "vigil.exe");         // %LOCALAPPDATA%\Programs\Spoke-Vigil
            var place = SpokeRecords.Locate(Vigil, now, reg, old);
            Assert.True(place.There);
            Assert.Equal(old, place.Folder);
            Assert.False(place.OwnSetup);

            File.WriteAllText(Path.Combine(now, "vigil.exe"), "x");  // once it is in the new place, that one counts
            Assert.Equal(now, SpokeRecords.Locate(Vigil, now, reg, old).Folder);

            reg.Write("Vigil", new SpokeRecord { Folder = Path.Combine(_dir, "Gone"), Version = "2.0.0", PutBy = "Spoke-Vigil setup" });
            File.Delete(Path.Combine(now, "vigil.exe"));
            var own = SpokeRecords.Locate(Vigil, now, reg, old);    // its own setup's record, its files in the old place
            Assert.True(own.OwnSetup);
            Assert.Equal("2.0.0", own.OwnVersion);
        }

        [Fact]
        public void A_record_with_no_files_is_not_installed()
        {
            var reg = new FakeSpokeRegistry();
            reg.Write("Vigil", new SpokeRecord { Folder = Path.Combine(_dir, "Gone"), Version = "1.0.0", PutBy = "Someone" });
            var place = SpokeRecords.Locate(Vigil, Folder("Spoke-Vigil"), reg);
            Assert.False(place.There);
            Assert.False(place.OwnSetup);
        }

        [Fact]
        public void Other_parts_have_no_record_and_are_in_their_folder_or_not_at_all()
        {
            var reg = new FakeSpokeRegistry();
            string qemu = Folder("QEMU", "qemu-system-x86_64.exe");
            var place = SpokeRecords.Locate(Qemu, qemu, reg);
            Assert.True(place.There);
            Assert.False(place.OwnSetup);
            Assert.False(SpokeRecords.Locate(Qemu, Folder("Empty"), reg).There);
        }

        [Fact]
        public void The_manager_records_itself_as_PutBy_Roda()
        {
            var r = SpokeRecords.ByManager(@"X:\Programs\Spoke-Vigil", "1.2.0");
            Assert.Equal("Roda", r.PutBy);
            Assert.True(r.ByRoda);
            Assert.True(new SpokeRecord { PutBy = "roda" }.ByRoda);
            Assert.False(new SpokeRecord { PutBy = "Vigil" }.ByRoda);
            Assert.False(new SpokeRecord().ByRoda);
        }

        // ---- 2674A: the uninstaller's list ----

        [Fact]
        public void The_uninstallers_list_holds_what_the_manager_put_outside_Rodas_folder()
        {
            var reg = new FakeSpokeRegistry();
            string roda = Path.Combine(_dir, "Roda");
            string drive = Path.Combine(_dir, "Drive");
            string programs = Path.Combine(_dir, "Programs");
            var places = new PartPlaces { RodaFolder = roda, DriveRoot = drive, ProgramsFolder = programs, DataRoot = _dir };
            var vigil = Vigil;
            var parts = new[] { Wallpapers, Qemu, vigil };
            reg.Write("Vigil", SpokeRecords.ByManager(Path.Combine(programs, "Spoke-Vigil"), "1.0.0"));
            var records = new Dictionary<string, InstalledPart>
            {
                ["wallpapers"] = new InstalledPart { Version = "0.4.800", Name = "Roda's wallpapers", Folder = Path.Combine(roda, "Wallpapers") },
                ["qemu"] = new InstalledPart { Version = "11.2.0" },                   // a first-slice record: no name, no folder
                ["vigil"] = new InstalledPart { Version = "1.0.0", Name = "Spoke-Vigil", Folder = Path.Combine(programs, "Spoke-Vigil") },
            };
            var list = SpokeRecords.Outside(records, parts, e => SpokeList.ResolveFolder(e.Folder, places), roda, reg);

            Assert.Equal(new[] { "Roda's QEMU", "Spoke-Vigil" }, list.Select(i => i.Name).ToArray());   // the wallpapers go with Roda
            Assert.Equal(Path.Combine(drive, "QEMU"), list[0].Folder);
            Assert.Null(list[0].Record);
            Assert.Equal("Vigil", list[1].Record);

            string text = SpokeRecords.Format(list);
            Assert.Equal(
                "name=Roda's QEMU\r\nfolder=" + Path.Combine(drive, "QEMU") + "\r\n" +
                "name=Spoke-Vigil\r\nfolder=" + Path.Combine(programs, "Spoke-Vigil") + "\r\nrecord=Vigil\r\n", text);
        }

        [Fact]
        public void A_Spoke_its_own_setup_took_over_is_never_on_the_uninstallers_list()
        {
            var reg = new FakeSpokeRegistry();
            string programs = Path.Combine(_dir, "Programs");
            reg.Write("Vigil", new SpokeRecord { Folder = Path.Combine(programs, "Spoke-Vigil"), Version = "2.0.0", PutBy = "Spoke-Vigil setup" });
            var records = new Dictionary<string, InstalledPart> { ["vigil"] = new InstalledPart { Version = "1.0.0", Folder = Path.Combine(programs, "Spoke-Vigil") } };
            Assert.Empty(SpokeRecords.Outside(records, new[] { Vigil }, e => null, Path.Combine(_dir, "Roda"), reg));
            Assert.Equal("", SpokeRecords.Format(Array.Empty<SpokeRecords.OutsideItem>()));
        }

        [Fact]
        public void The_uninstallers_list_leaves_out_what_it_cannot_place()
        {
            var records = new Dictionary<string, InstalledPart>
            {
                ["gone"] = new InstalledPart { Version = "1.0.0" },                               // not in the list, no folder
                ["odd"] = new InstalledPart { Version = "1.0.0", Folder = "relative" },           // never a relative path
            };
            Assert.Empty(SpokeRecords.Outside(records, Array.Empty<PartEntry>(), e => null, Path.Combine(_dir, "Roda"), new FakeSpokeRegistry()));
            Assert.Empty(SpokeRecords.Outside(null, null, null, null, null));
        }

        [Fact]
        public void A_name_with_a_line_break_cannot_add_a_line_to_the_list()
        {
            var records = new Dictionary<string, InstalledPart> { ["x"] = new InstalledPart { Name = "Evil\r\nfolder=C:\\Windows", Folder = Path.Combine(_dir, "X") } };
            string text = SpokeRecords.Format(SpokeRecords.Outside(records, null, null, Path.Combine(_dir, "Roda"), null));
            Assert.Equal(2, text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
            Assert.DoesNotContain("\r\nfolder=C:\\Windows", text);
        }

        [Fact]
        public void PartRecords_keeps_the_name_and_folder()
        {
            var records = new PartRecords(Path.Combine(_dir, "parts-installed.json"));
            records.Set("qemu", new InstalledPart { Version = "11.2.0", Name = "Roda's QEMU", Folder = @"X:\Roda\QEMU" });
            var again = new PartRecords(Path.Combine(_dir, "parts-installed.json"));
            Assert.Equal(@"X:\Roda\QEMU", again.Get("qemu").Folder);
            Assert.Equal("Roda's QEMU", again.All()["qemu"].Name);
        }
    }

    public sealed class PartSignatureTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-spoke-tests-" + Guid.NewGuid().ToString("N"));

        public PartSignatureTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private string Package(params string[] files)
        {
            string root = Path.Combine(_dir, "pkg-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            foreach (string f in files)
            {
                string path = Path.Combine(root, f);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "x");
            }
            return root;
        }

        [Fact]
        public void The_signer_is_read_from_the_list()
        {
            var list = SpokeList.Parse("{\"format\":1,\"parts\":[{\"id\":\"vigil\",\"name\":\"Spoke-Vigil\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-Vigil\",\"asset\":\"*.zip\",\"folder\":\"programs:Spoke-Vigil\",\"check\":\"vigil.exe\",\"signer\":\" Example Signer \"}," +
                "{\"id\":\"qemu\",\"name\":\"Roda's QEMU\",\"kind\":\"program\",\"repository\":\"Erlbon/qemu\",\"asset\":\"*.zip\",\"folder\":\"drive:QEMU\",\"check\":\"q.exe\"}]}");
            Assert.Equal("Example Signer", list[0].Signer);
            Assert.Null(list[1].Signer);
        }

        [Fact]
        public void Without_a_signer_nothing_is_checked()
        {
            var check = new FakeSignatureCheck();
            Assert.Null(PartSignature.WhyNotSigned(Package("a.exe"), null, check));
            Assert.Null(PartSignature.WhyNotSigned(Package("a.exe"), " ", check));
            Assert.Empty(check.Asked);
        }

        [Fact]
        public void Every_exe_and_dll_signed_by_the_signer_passes()
        {
            var check = new FakeSignatureCheck();
            check.Signers["a.exe"] = "Example Signer";
            check.Signers["b.dll"] = "example signer";                     // the name is compared without case
            string pkg = Package("a.exe", "lib/b.dll", "readme.txt", "share/x.json");
            Assert.Null(PartSignature.WhyNotSigned(pkg, "Example Signer", check));
            Assert.Equal(new[] { "a.exe", "b.dll" }, check.Asked.OrderBy(x => x).ToArray());   // other files are not asked about
        }

        [Fact]
        public void A_part_that_is_its_own_setup_gets_the_same_check_on_that_one_file()
        {
            var check = new FakeSignatureCheck();
            string setup = Path.Combine(Package("setup.exe"), "setup.exe");
            Assert.NotNull(PartSignature.WhyFileNotSigned(setup, "setup.exe", "Example Signer", check));   // unsigned
            check.Signers["setup.exe"] = "Someone Else";
            Assert.NotNull(PartSignature.WhyFileNotSigned(setup, "setup.exe", "Example Signer", check));
            check.Signers["setup.exe"] = "Example Signer";
            Assert.Null(PartSignature.WhyFileNotSigned(setup, "setup.exe", "Example Signer", check));
        }

        [Fact]
        public void An_unsigned_file_is_refused_by_name()
        {
            var check = new FakeSignatureCheck();
            check.Signers["a.exe"] = "Example Signer";
            string why = PartSignature.WhyNotSigned(Package("a.exe", "lib/b.dll"), "Example Signer", check);
            Assert.NotNull(why);
            Assert.Contains("b.dll", why);                 // the message is in the user's language; the file is named
            Assert.DoesNotContain("a.exe", why);
        }

        [Fact]
        public void A_file_signed_by_someone_else_is_refused()
        {
            var check = new FakeSignatureCheck();
            check.Signers["a.exe"] = "Someone Else";
            string why = PartSignature.WhyNotSigned(Package("a.exe"), "Example Signer", check);
            Assert.NotNull(why);
            Assert.Contains("Someone Else", why);
            Assert.Contains("Example Signer", why);
        }

        [Fact]
        public void A_missing_folder_or_check_is_refused()
        {
            Assert.NotNull(PartSignature.WhyNotSigned(Path.Combine(_dir, "none"), "Example Signer", new FakeSignatureCheck()));
            Assert.NotNull(PartSignature.WhyNotSigned(Package("a.exe"), "Example Signer", null));
        }

        [Fact]
        public void The_real_check_does_not_trust_an_unsigned_file()
        {
            string file = Path.Combine(_dir, "unsigned.exe");
            File.WriteAllBytes(file, new byte[] { 0x4D, 0x5A, 0, 0 });
            var info = new WinTrustCheck().Check(file);
            Assert.False(info.Trusted);
            Assert.Null(info.Signer);
        }

        [Fact]
        public void A_package_that_fails_the_check_is_not_put_in_place()
        {
            string target = Path.Combine(_dir, "Spoke-Vigil");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "vigil.exe"), "old");
            string zip = Path.Combine(_dir, "vigil.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                using var w = new StreamWriter(archive.CreateEntry("vigil.exe").Open());
                w.Write("new");
            }
            var check = new FakeSignatureCheck();       // signs nothing
            var e = Assert.Throws<InvalidDataException>(() =>
                PartFiles.UnpackInto(zip, target, "vigil.exe", root => PartSignature.WhyNotSigned(root, "Example Signer", check)));
            Assert.Contains("vigil.exe", e.Message);
            Assert.Equal("old", File.ReadAllText(Path.Combine(target, "vigil.exe")));      // the folder is as it was
            Assert.Single(Directory.GetFileSystemEntries(target));                          // and the unpacked copy is gone

            check.Signers["vigil.exe"] = "Example Signer";
            PartFiles.UnpackInto(zip, target, "vigil.exe", root => PartSignature.WhyNotSigned(root, "Example Signer", check));
            Assert.Equal("new", File.ReadAllText(Path.Combine(target, "vigil.exe")));
        }

        [Fact]
        public void An_update_that_cannot_move_a_running_file_leaves_the_old_part_whole()
        {
            string target = Path.Combine(_dir, "Spoke-Locked");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "a.txt"), "old a");
            File.WriteAllText(Path.Combine(target, "vigil.exe"), "old exe");
            string zip = Path.Combine(_dir, "locked.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (string name in new[] { "vigil.exe", "a.txt" })
                {
                    using var w = new StreamWriter(archive.CreateEntry(name).Open());
                    w.Write("new");
                }
            }
            using (new FileStream(Path.Combine(target, "vigil.exe"), FileMode.Open, FileAccess.Read, FileShare.None))   // a running exe
                Assert.ThrowsAny<IOException>(() => PartFiles.UnpackInto(zip, target, "vigil.exe"));
            Assert.Equal("old exe", File.ReadAllText(Path.Combine(target, "vigil.exe")));
            Assert.Equal("old a", File.ReadAllText(Path.Combine(target, "a.txt")));
            Assert.Equal(2, Directory.GetFileSystemEntries(target).Length);   // no .new- or .old- folder left
        }
    }
}
