// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Capio.Engine.Managers;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using Roda.AppGrabber;
using Roda.Programs;
using Xunit;

namespace Roda.Programs.Tests
{
    public class ProgramsTests
    {
        private static PackageUpdate Update(string id, string name, string from, string to, MatchConfidence match = MatchConfidence.Confirmed) =>
            new PackageUpdate
            {
                Installed = new InstalledPackage
                {
                    Key = new PackageKey("pinget", "winget", id),
                    Name = name,
                    InstalledVersion = from,
                    LocalId = "ARP\\Machine\\X64\\" + id,
                    Match = match,
                },
                AvailableVersion = to,
            };

        [Fact]
        public void NoUpdatesMeansNoAlert()
        {
            Assert.Null(UpdatesAlert.Text(Array.Empty<PackageUpdate>()));
            Assert.Null(UpdatesAlert.Text(null));
        }

        [Fact]
        public void AlertNamesOneProgram()
        {
            var text = UpdatesAlert.Text(new[] { Update("Mozilla.Firefox", "Firefox", "1", "2") }).Value;
            Assert.Equal("1 program has an update", text.Title);
            Assert.Equal("Firefox.", text.Message);
        }

        [Fact]
        public void AlertListsThreeAndCountsTheRest()
        {
            var updates = new[]
            {
                Update("A", "Alpha", "1", "2"), Update("B", "Beta", "1", "2"), Update("C", "Gamma", "1", "2"),
                Update("D", "Delta", "1", "2"), Update("E", "Epsilon", "1", "2"),
            };
            var text = UpdatesAlert.Text(updates).Value;
            Assert.Equal("5 programs have updates", text.Title);
            Assert.Equal("Alpha, Beta, Gamma and 2 more.", text.Message);

            var three = UpdatesAlert.Text(updates.Take(3).ToList()).Value;
            Assert.Equal("Alpha, Beta and Gamma.", three.Message);
        }

        [Fact]
        public void AlertWarnsAboutNameOnlyMatches()
        {
            var text = UpdatesAlert.Text(new[]
            {
                Update("A", "Alpha", "1", "2"),
                Update("B", "Beta", "1", "2", MatchConfidence.NameOnly),
            }).Value;
            Assert.Equal("Alpha and Beta. 1 of them is linked by its name only: check it before updating.", text.Message);
        }

        [Fact]
        public void SignatureChangesOnlyWithPackagesOrVersions()
        {
            var a = new[] { Update("A", "Alpha", "1", "2"), Update("B", "Beta", "1", "3") };
            var sameOtherOrder = new[] { Update("B", "Beta", "1", "3"), Update("A", "Alpha", "1.5", "2") };
            var newVersion = new[] { Update("A", "Alpha", "1", "2"), Update("B", "Beta", "1", "4") };
            Assert.Equal(UpdatesAlert.Signature(a), UpdatesAlert.Signature(sameOtherOrder));
            Assert.NotEqual(UpdatesAlert.Signature(a), UpdatesAlert.Signature(newVersion));
            Assert.Equal("", UpdatesAlert.Signature(null));
        }

        [Fact]
        public void TranslationIsUsedAndABrokenOneFallsBack()
        {
            var before = ProgramsText.Translate;
            try
            {
                ProgramsText.Translate = s => s == "{0} programs have updates" ? "{0} programmer har oppdateringer" : s;
                Assert.Equal("2 programmer har oppdateringer", UpdatesAlert.Text(new[] { Update("A", "A", "1", "2"), Update("B", "B", "1", "2") }).Value.Title);
                ProgramsText.Translate = s => s == "{0} programs have updates" ? "{1} feil" : s;
                Assert.Equal("2 programs have updates", ProgramsText.F("{0} programs have updates", 2));
                ProgramsText.Translate = s => throw new InvalidOperationException();
                Assert.Equal("Close", ProgramsText.L("Close"));
            }
            finally
            {
                ProgramsText.Translate = before;
            }
        }

        [Fact]
        public void RecommendedListIsWellFormed()
        {
            IReadOnlyList<ProgramEntry> list = RecommendedList.Read();
            Assert.True(list.Count >= 20);
            foreach (ProgramEntry e in list)
            {
                Assert.True(e.Id != null || e.Choco != null, "line " + e.Line + " has no package");
                Assert.False(string.IsNullOrWhiteSpace(e.Name), "line " + e.Line + " has no name");
                Assert.NotNull(FreedesktopCategories.ColumnOf(e.Categories.FirstOrDefault()));
            }
            Assert.Equal(list.Count, list.Select(e => (e.Id ?? "choco:" + e.Choco).ToLowerInvariant()).Distinct().Count());
            Assert.Equal(list.Count(e => e.Choco != null), list.Where(e => e.Choco != null).Select(e => e.Choco.ToLowerInvariant()).Distinct().Count());
            IReadOnlyDictionary<int, string> licences = RecommendedList.Licences();
            Assert.All(list, e => Assert.True(licences.ContainsKey(e.Line), "line " + e.Line + " has no licence"));
        }

        [Fact]
        public void OffersAreTheWholeListInTheMenusOrderWithNothingTicked()
        {
            IReadOnlyList<ProgramOffer> all = ProgramOffer.Read();
            List<ProgramOffer> offers = all.Where(o => !o.IsWeb).ToList();
            Assert.Equal(RecommendedList.Read().Count, offers.Count);
            // 3912B: the web apps follow, each a web address and a name, nothing installed by ticking
            List<ProgramOffer> web = all.Skip(offers.Count).ToList();
            Assert.NotEmpty(web);
            Assert.All(web, o => { Assert.True(o.IsWeb); Assert.StartsWith("https://", o.WebAddress); Assert.False(string.IsNullOrEmpty(o.Name)); });
            Assert.All(offers, o => Assert.False(o.IsTicked || o.IsInstalled));
            Assert.All(offers, o => Assert.Equal(RecommendedList.Licences().GetValueOrDefault(o.Entry.Line, ""), o.Licence));
            List<string> columns = FreedesktopCategories.Columns().Select(c => c.Code).ToList();
            List<int> order = offers.Select(o => columns.FindIndex(c => c.Equals(o.Column, StringComparison.OrdinalIgnoreCase))).ToList();
            Assert.Equal(order.OrderBy(i => i), order);
        }

        [Fact]
        public void OpenSourceMeansALicenceThatIsNotFreewareOrProprietary()
        {
            Assert.True(RecommendedList.IsOpenSource("GPL-3.0"));
            Assert.False(RecommendedList.IsOpenSource("freeware"));
            Assert.False(RecommendedList.IsOpenSource("Proprietary"));
            Assert.False(RecommendedList.IsOpenSource(""));
        }

        private static PackageUpdate ChocoUpdate(string id, string name = null) =>
            new PackageUpdate
            {
                Installed = new InstalledPackage { Key = new PackageKey("chocolatey", "chocolatey", id), Name = name ?? id, InstalledVersion = "1.0", LocalId = "Chocolatey\\" + id },
                AvailableVersion = "2.0",
            };

        [Fact]
        public void UpdateNamesLoseTheirVersionAndTags()
        {
            Assert.Equal("Everything", UpdateRows.CleanName("Everything 1.4.1.1028 (x64)"));
            Assert.Equal("DataGrip", UpdateRows.CleanName("DataGrip 2026.2.5"));
            Assert.Equal("Cursor", UpdateRows.CleanName("Cursor (User)"));
            Assert.Equal("7-Zip", UpdateRows.CleanName("7-Zip"));
        }

        [Fact]
        public void AnInstallTwinJoinsItsProgramAndAnOrphanStays()
        {
            PackageUpdate zip = ChocoUpdate("7zip"), zipInstall = ChocoUpdate("7zip.install"), ahk = ChocoUpdate("autohotkey.portable");
            IReadOnlyList<UpdateRow> rows = UpdateRows.Fold(new[] { zip, zipInstall, ahk });
            Assert.Equal(2, rows.Count);
            UpdateRow joined = rows.Single(r => r.Main == zip);
            Assert.Equal(new[] { zipInstall }, joined.Twins);
            Assert.Empty(rows.Single(r => r.Main == ahk).Twins);
        }

        [Fact]
        public void AProgramGetsItsNameFromRodasListElseACleanOne()
        {
            IReadOnlyList<ProgramEntry> known = RecommendedList.Read();
            Assert.Equal("7-Zip", UpdateRows.NiceName(ChocoUpdate("7zip").Installed, known));
            Assert.Equal("Whatever", UpdateRows.NiceName(ChocoUpdate("whatever", "Whatever 3.1 (x64)").Installed, known));
        }

        [Fact]
        public void RecommendedListGroupsInTheMenusOrder()
        {
            IReadOnlyList<RecommendedGroup> groups = RecommendedList.Group(RecommendedList.Read());
            List<string> columns = FreedesktopCategories.Columns().Select(c => c.Code).ToList();
            List<int> order = groups.Select(g => columns.FindIndex(c => c.Equals(g.Column, StringComparison.OrdinalIgnoreCase))).ToList();
            Assert.DoesNotContain(-1, order);
            Assert.Equal(order.OrderBy(i => i), order);
            Assert.Contains(groups, g => g.Column == "Network" && g.Entries.Any(e => e.Choco == "filezilla" && e.Id == null));
        }

        [Fact]
        public void UnknownCategoryGoesUnderOther()
        {
            var groups = RecommendedList.Group(new[] { new ProgramEntry { Id = "X.Y", Name = "X", Categories = new[] { "NoSuchThing" } } });
            Assert.Single(groups);
            Assert.Equal("", groups[0].Column);
            Assert.Equal("Other", groups[0].Heading);
        }

        [Fact]
        public void InstalledAsFindsWingetChocolateyAndClaimedPrograms()
        {
            var firefox = new ProgramEntry { Id = "Mozilla.Firefox", Choco = "firefox", Name = "Firefox" };
            var git = new ProgramEntry { Id = "Git.Git", Choco = "git", Name = "Git" };
            var vlc = new ProgramEntry { Id = "VideoLAN.VLC", Choco = "vlc", Name = "VLC" };
            var zilla = new ProgramEntry { Choco = "filezilla", Name = "FileZilla" };
            var gimp = new ProgramEntry { Id = "GIMP.GIMP.3", Choco = "gimp", Name = "GIMP" };

            InstalledPackage Pkg(string manager, string source, string id, string version) => new InstalledPackage
            {
                Key = new PackageKey(manager, source, id), Name = id, InstalledVersion = version, LocalId = id,
            };
            var installed = new ScanResult<InstalledPackage>(
                new[] { Pkg("pinget", "winget", "Mozilla.Firefox", "146.0"), Pkg("chocolatey", "chocolatey", "git", "2.52.0"), Pkg("chocolatey", "chocolatey", "filezilla", "3.69") },
                Array.Empty<string>())
            {
                Hidden = new[] { new HiddenProgram(new PackageKey("pinget", "winget", "VideoLAN.VLC"), "ARP\\Machine\\X64\\VLC", new PackageKey("chocolatey", "chocolatey", "vlc")) },
            };

            Assert.Equal("146.0", RecommendedList.InstalledAs(firefox, installed));
            Assert.Equal("2.52.0", RecommendedList.InstalledAs(git, installed));
            Assert.Equal("3.69", RecommendedList.InstalledAs(zilla, installed));
            Assert.Equal("chocolatey/vlc", RecommendedList.InstalledAs(vlc, installed));
            Assert.Null(RecommendedList.InstalledAs(gimp, installed));
        }

        [Fact]
        public void HelperCommandLineCarriesTheWholeBatchQuoted()
        {
            var batch = new[]
            {
                ProgramOperation.Install(new ProgramEntry { Choco = "filezilla", Name = "FileZilla" }),
                ProgramOperation.Install(new ProgramEntry { Id = "Git.Git", Choco = "git" }),
                new ProgramOperation(OperationKind.Update, "chocolatey", "bad\"id", "Bad"),
            };
            Assert.Equal("\"C:\\T\\r 1.json\" --accept-agreements install \"chocolatey\" \"filezilla\" \"-\" install \"winget\" \"Git.Git\" \"git\" update \"chocolatey\" \"badid\" \"-\"",
                ProgramsService.HelperArguments(batch, "C:\\T\\r 1.json", accept: true));
            Assert.Equal("\"C:\\T\\\\\" install \"chocolatey\" \"filezilla\" \"-\"",
                ProgramsService.HelperArguments(batch.Take(1).ToList(), "C:\\T\\", accept: false));
            Assert.Equal("chocolatey/git", batch[1].ChocolateyOnly.Source + "/" + batch[1].ChocolateyOnly.Id);
        }

        [Theory]
        [InlineData(false, false, true)]    // a standard user: Windows' prompt would ask for another account
        [InlineData(false, true, false)]    // an administrator before the prompt: a yes is enough
        [InlineData(true, false, false)]    // already elevated: no prompt at all
        public void OnlyAStandardUserIsToldChocolateyNeedsAnAdministratorAccount(bool elevated, bool canElevateAsSelf, bool standard)
        {
            Assert.Equal(standard, ProgramsService.IsStandardUser(elevated, canElevateAsSelf));
            var op = ProgramOperation.Install(new ProgramEntry { Choco = "filezilla", Name = "FileZilla" });
            OperationResult refused = ProgramsService.NeedsAdminAccount(op);
            Assert.Equal(OperationOutcome.Refused, refused.Outcome);
            Assert.Contains("administrator account", refused.Message);
        }

        [Fact]
        public void ResultsAreReadAsTheHelperWritesThem_AHalfWrittenLineWaits()
        {
            string file = Path.Combine(Path.GetTempPath(), "roda-programs-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                string Line(string id) => JsonSerializer.Serialize(new OperationResult { Kind = OperationKind.Install, Source = "winget", Id = id, Outcome = OperationOutcome.Done, Message = "ok" });
                Assert.Empty(ProgramsService.ReadResults(file));
                using (var helper = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(helper))
                {
                    writer.Write(Line("A") + "\n" + Line("B").Substring(0, 20));
                    writer.Flush();
                    Assert.Equal(new[] { "A" }, ProgramsService.ReadResults(file).Select(r => r.Id));
                    writer.Write(Line("B").Substring(20) + "\n");
                    writer.Flush();
                    Assert.Equal(new[] { "A", "B" }, ProgramsService.ReadResults(file).Select(r => r.Id));
                }
                Assert.EndsWith(".control", ProgramsService.ControlFileFor(file));
            }
            finally
            {
                File.Delete(file);
            }
        }

        // The elevated helper's argument checks are its only guard (it runs as administrator).
        [Theory]
        [InlineData("winget", true)]
        [InlineData("MSStore", true)]
        [InlineData("scoop", false)]
        [InlineData("", false)]
        public void TheHelperAcceptsOnlyKnownSources(string source, bool accepted) =>
            Assert.Equal(accepted, Roda.Programs.Elevated.Program.IsValidSource(source));

        [Theory]
        [InlineData("Mozilla.Firefox", true)]
        [InlineData("-source", false)]
        [InlineData("/all", false)]
        [InlineData("a b", false)]
        [InlineData("a&calc", true)]
        [InlineData("", false)]
        public void TheHelperRejectsPackageIdsThatLookLikeSwitches(string id, bool accepted) =>
            Assert.Equal(accepted, Roda.Programs.Elevated.Program.IsValidPackageId(id));

        [Fact]
        public void TheHelperWritesItsResultOnlyToAFreshNamedFileInTheTempFolder()
        {
            string name = "roda-programs-" + Guid.NewGuid().ToString("N") + ".json";
            string good = Path.Combine(Path.GetTempPath(), name);
            Assert.True(Roda.Programs.Elevated.Program.TryValidateResultFile(good, out string path));
            Assert.Equal(Path.GetFullPath(good), path);

            Assert.False(Roda.Programs.Elevated.Program.TryValidateResultFile(Path.Combine(Path.GetTempPath(), "sub", "..", "..", name), out _));
            Assert.False(Roda.Programs.Elevated.Program.TryValidateResultFile(Path.Combine(Path.GetTempPath(), "other.json"), out _));
            Assert.False(Roda.Programs.Elevated.Program.TryValidateResultFile(Path.Combine(Path.GetTempPath(), "sub", name), out _));

            File.WriteAllText(good, "planted");
            try { Assert.False(Roda.Programs.Elevated.Program.TryValidateResultFile(good, out _)); }
            finally { File.Delete(good); }
        }

        [Fact]
        public void TheHelperParsesWholeOperationsAndRefusesBadOnes()
        {
            Assert.True(Roda.Programs.Elevated.Program.TryParse(new[] { "r.json", "--accept-agreements", "install", "winget", "A.B", "choco-id", "uninstall", "chocolatey", "C.D", "-" }, out _, out bool accept, out var ops));
            Assert.True(accept);
            Assert.Equal(2, ops.Length);
            Assert.Equal("choco-id", ops[0].Choco);
            Assert.Null(ops[1].Choco);

            Assert.False(Roda.Programs.Elevated.Program.TryParse(new[] { "r.json", "install", "winget", "A.B" }, out _, out _, out _));
            Assert.False(Roda.Programs.Elevated.Program.TryParse(new[] { "r.json", "format", "winget", "A.B", "-" }, out _, out _, out _));
            Assert.False(Roda.Programs.Elevated.Program.TryParse(new[] { "r.json", "install", "evil", "A.B", "-" }, out _, out _, out _));
            Assert.False(Roda.Programs.Elevated.Program.TryParse(new[] { "r.json", "update", "winget", "A.B", "choco-id" }, out _, out _, out _));
        }

        [Fact]
        public async Task StopEndsAPause()
        {
            var batch = new ProgramBatch(Array.Empty<ProgramOperation>());
            Assert.True(await batch.WaitToGoAsync());
            batch.Pause();
            Task<bool> waiting = batch.WaitToGoAsync();
            await Task.Delay(300);
            Assert.False(waiting.IsCompleted);
            batch.Stop();
            Assert.False(await waiting);
        }
    }
}
