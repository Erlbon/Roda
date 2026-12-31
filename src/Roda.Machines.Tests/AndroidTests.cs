// Tests for the Android room's engine side (10 Dec 2026, ROADMAP 3ad): reading Aesop Fenestra's answers, the command lines
// Roda gives it, finding aesopfenestra.exe, and the Start menu shortcuts' names, icons and arguments. No Aesop Fenestra is
// started (a .cmd stands in for it) and no window is shown; the one real shortcut is written in the test's own temp folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class AesopFenestraOutputTests
    {
        [Fact]
        public void TextListIsRead()
        {
            string text = "org.example.calc\n  launch activity: org.example.calc.Main\n  source: C:\\x\\apps\\org.example.calc\\source.apk\n  size: 12345 bytes\n" +
                          "com.other\r\n  launch activity: com.other.A\r\n  size: 7 bytes\r\n";
            List<AndroidApp> apps = AesopFenestraOutput.ParseListText(text);
            Assert.Equal(2, apps.Count);
            Assert.Equal("org.example.calc", apps[0].Package);
            Assert.Equal("org.example.calc.Main", apps[0].LaunchActivity);
            Assert.Equal(12345, apps[0].SourceSize);
            Assert.Equal("org.example.calc", apps[0].DisplayName);   // no label in the text list
            Assert.Equal(7, apps[1].SourceSize);
        }

        [Fact]
        public void NoPackagesIsAnEmptyList() => Assert.Empty(AesopFenestraOutput.ParseListText("no packages installed\n"));

        [Fact]
        public void JsonListIsRead()
        {
            string json = "[{\"package\":\"org.example.calc\",\"label\":\"OpenCalc\",\"version_name\":\"3.2.0\",\"version_code\":42," +
                          "\"launch_activity\":\"org.example.calc.Main\",\"source_size\":100,\"data_size\":5},{\"label\":\"no package\"}]";
            List<AndroidApp> apps = AesopFenestraOutput.ParseListJson(json);
            AndroidApp a = Assert.Single(apps);
            Assert.Equal("OpenCalc", a.DisplayName);
            Assert.Equal("3.2.0", a.VersionName);
            Assert.Equal(42, a.VersionCode);
            Assert.Equal(100, a.SourceSize);
            Assert.Equal(5, a.DataSize);
        }

        [Fact]
        public void JsonListWithoutDataSizeSaysUnknown()
        {
            AndroidApp a = Assert.Single(AesopFenestraOutput.ParseListJson("[{\"package\":\"p\"}]"));
            Assert.Equal(-1, a.DataSize);
        }

        [Fact]
        public void TextIsNotAJsonList() => Assert.Null(AesopFenestraOutput.ParseListJson("org.example.calc\n  size: 1 bytes"));

        [Fact]
        public void InspectJsonIsRead()
        {
            AndroidApp a = AesopFenestraOutput.ParseInspectJson("{\"package\":\"p\",\"label\":\"P\",\"version_name\":\"1.0\",\"signer_sha256\":\"ab\"}");
            Assert.Equal("P", a.Label);
            Assert.Equal("ab", a.SignerSha256);
            Assert.Null(AesopFenestraOutput.ParseInspectJson("error: no such file"));
        }

        [Fact]
        public void FeaturesAreRead()
        {
            var f = AesopFenestraOutput.ParseFeatures("{\"version\":\"0.2.0\",\"features\":[\"prefix\",\"list-json\",\"keep-data\"]}");
            Assert.Contains(AesopFenestraFeature.ListJson, f);
            Assert.Contains(AesopFenestraFeature.KeepData, f);
            Assert.DoesNotContain(AesopFenestraFeature.Size, f);
            Assert.Equal("0.2.0", AesopFenestraOutput.ParseVersion("{\"version\":\"0.2.0\",\"features\":[]}"));
        }

        [Fact]
        public void AnOlderAesopFenestraHasNoFeatures()
        {
            Assert.Empty(AesopFenestraOutput.ParseFeatures("error: version is not an APK"));
            Assert.Empty(AesopFenestraOutput.ParseFeatures(""));
            Assert.Null(AesopFenestraOutput.ParseVersion(null));
        }
    }

    public class FDroidOutputTests
    {
        private static System.Text.Json.Nodes.JsonObject Answer(string line)
        {
            FDroidResult r = FDroidOutput.Result(0, line, "");
            Assert.True(r.Ok, r.Message);
            return r.Answer;
        }

        [Fact]
        public void ASearchIsReadAndWhatIsMissingIsUnknown()
        {
            FDroidList list = FDroidOutput.List(Answer(
                "{\"index\":{\"timestamp\":1766448000000,\"stale\":true},\"total\":37,\"apps\":[" +
                "{\"package\":\"org.example.calc\",\"label\":\"OpenCalc\",\"summary\":\"A calculator\",\"icon\":null,\"version_name\":\"3.2.0\",\"download_size\":4200000," +
                "\"anti_features\":[\"NonFreeNet\"],\"blocks\":[\"min_sdk\"],\"warnings\":[\"native_code\"],\"google_services\":\"possible\",\"update\":true}," +
                "{\"label\":\"no package\"},null,7,{\"package\":\"p\",\"blocks\":\"not a list\"}]}"));
            Assert.Equal(37, list.Total);
            Assert.True(list.Stale);
            Assert.Equal(new DateTime(2025, 12, 23, 0, 0, 0, DateTimeKind.Utc), list.Made.Value.ToUniversalTime());
            Assert.Equal(2, list.Apps.Count);
            FDroidApp calc = list.Apps[0];
            Assert.Equal("OpenCalc", calc.DisplayName);
            Assert.Equal("A calculator", calc.Summary);
            Assert.Equal(4200000, calc.DownloadSize);
            Assert.Equal("NonFreeNet", Assert.Single(calc.AntiFeatures).Id);
            Assert.Equal(new[] { "min_sdk" }, calc.Blocks);
            Assert.Equal(new[] { "native_code" }, calc.Warnings);
            Assert.Equal("possible", calc.GoogleServices);
            Assert.True(calc.Update);
            FDroidApp bare = list.Apps[1];
            Assert.Equal("p", bare.DisplayName);
            Assert.Equal(-1, bare.DownloadSize);
            Assert.Null(bare.GoogleServices);
            Assert.False(bare.Update);
            Assert.Empty(bare.Blocks);
        }

        [Fact]
        public void AnAppsPageIsPlainText()
        {
            FDroidApp a = FDroidOutput.App(Answer(
                "{\"package\":\"p\",\"license\":\"MIT\",\"description\":\"<b>Fast</b> &amp; small.<br>Needs 1 < 2.<ul><li>One</li><li>Two</li></ul><script src='x'></script>\"," +
                "\"anti_features\":[{\"id\":\"Ads\",\"name\":\"Ads\",\"reason\":\"A banner\"}]}"));
            Assert.Equal("Fast & small.\nNeeds 1 < 2.\n\u2013 One\n\u2013 Two", a.Description);
            Assert.Equal("MIT", a.License);
            Assert.Equal(new FDroidWarning("Ads", "Ads", "A banner"), Assert.Single(a.AntiFeatures));
        }

        [Fact]
        public void UpdatesAndPicturesAreRead()
        {
            FDroidApp u = Assert.Single(FDroidOutput.Updates(Answer(
                "{\"index\":{},\"updates\":[{\"package\":\"p\",\"label\":\"P\",\"installed_version_name\":\"1.0\",\"version_name\":\"1.1\",\"download_size\":9}]}")));
            Assert.Equal("1.0", u.InstalledVersionName);
            Assert.Equal("1.1", u.VersionName);
            Dictionary<string, string> files = FDroidOutput.Pictures(Answer(
                "{\"images\":[{\"package\":\"p\",\"kind\":\"icon\",\"id\":\"a\",\"path\":\"C:\\\\x\\\\p.png\"},{\"package\":\"p\",\"kind\":\"screenshot\",\"path\":\"C:\\\\x\\\\s.png\"},{\"package\":\"q\",\"kind\":\"icon\"}],\"failed\":[]}"));
            Assert.Equal(@"C:\x\p.png", Assert.Single(files).Value);
        }

        [Fact]
        public void APictureThatDidNotComeIsAskedForAgainOnlyWhenTheCauseMayPass()
        {
            // "fdroid images" ends with exit 0 and a "failed" list, even when every picture failed
            System.Text.Json.Nodes.JsonObject answer = Answer(
                "{\"images\":[],\"failed\":[" +
                "{\"package\":\"a\",\"kind\":\"icon\",\"id\":\"x\",\"error\":{\"code\":\"offline\",\"message\":\"m\"}}," +
                "{\"package\":\"b\",\"kind\":\"icon\",\"id\":\"y\",\"error\":{\"code\":\"truncated\",\"message\":\"m\"}}," +
                "{\"package\":\"c\",\"kind\":\"icon\",\"id\":\"z\",\"error\":{\"code\":\"hash_mismatch\",\"message\":\"m\"}}," +
                "{\"package\":\"d\",\"kind\":null,\"id\":null,\"error\":{\"code\":\"not_found\",\"message\":\"m\"}}]}");
            Assert.Empty(FDroidOutput.Pictures(answer));
            Assert.Equal(new[] { "a", "b" }, FDroidOutput.PicturesToTryAgain(answer).OrderBy(p => p));
            Assert.Empty(FDroidOutput.PicturesToTryAgain(Answer("{\"images\":[]}")));
        }

        [Fact]
        public void ProgressIsToldFromOtherLines()
        {
            Assert.Equal(new FDroidProgress("download", 3, 9), FDroidOutput.Progress("{\"progress\":\"download\",\"done\":3,\"total\":9}"));
            Assert.Equal(new FDroidProgress("install", 0, 0), FDroidOutput.Progress("{\"progress\":\"install\"}"));
            Assert.Null(FDroidOutput.Progress("error: no connection"));
            Assert.Null(FDroidOutput.Progress("{\"progress\":"));
        }

        [Fact]
        public void AFailedRunSaysWhy()
        {
            FDroidResult r = FDroidOutput.Result(1, "{\"error\":{\"code\":\"offline\",\"message\":\"no connection\"}}", "error: no connection\n");
            Assert.False(r.Ok);
            Assert.Equal("offline", r.Code);
            Assert.Equal("no connection", r.Message);
            // it ended before it could answer: the last line on stderr is all there is
            FDroidResult crashed = FDroidOutput.Result(1, null, "warning: x\nerror: out of memory\n");
            Assert.Null(crashed.Code);
            Assert.Equal("error: out of memory", crashed.Message);
            // an answer that is no answer is a failure too, whatever the exit code says
            Assert.False(FDroidOutput.Result(0, "Fetching...", "").Ok);
            Assert.False(FDroidOutput.Result(0, null, "").Ok);
            Assert.False(FDroidOutput.Result(0, "{\"error\":{\"code\":\"busy\"}}", "").Ok);
        }
    }

    /// <summary>The runner against a small .cmd in place of aesopfenestra.exe.</summary>
    public class FDroidRunTests : IDisposable
    {
        private readonly TempFolder _temp = new TempFolder();

        public void Dispose() => _temp.Dispose();

        private string File_(string name) => Path.Combine(_temp.Path, name);

        private AesopFenestra Engine(params string[] lines)
        {
            File.WriteAllLines(File_("wd.cmd"), new[] { "@echo off" }.Concat(lines));
            return new AesopFenestra(File_("wd.cmd"), _temp.Path);
        }

        private const string Download = "echo {\"progress\":\"download\",\"done\":1,\"total\":9} 1>&2";
        private const string Install = "echo {\"progress\":\"install\"} 1>&2";
        private const string Forever = ":again\r\nping -n 2 127.0.0.1 >nul\r\ngoto again";
        private const string UntilTold = ":wait\r\nif not exist \"%~dp0go\" (ping -n 2 127.0.0.1 >nul & goto wait)";

        [Fact]
        public void ProgressComesWhileItRunsAndTheFirstLineIsTheAnswer()
        {
            // the run ends only after its progress has been heard
            AesopFenestra engine = Engine(Download, UntilTold, "echo {\"timestamp\":5}", "echo {\"timestamp\":6}");
            var heard = new List<FDroidProgress>();
            FDroidResult r = engine.RunFDroid(AesopFenestraArgs.FDroidRefresh(), p => { heard.Add(p); File.WriteAllText(File_("go"), ""); }, silentMs: 20000);
            Assert.Equal(new FDroidProgress("download", 1, 9), Assert.Single(heard));
            Assert.True(r.Ok, r.Message);
            Assert.Equal("5", r.Answer["timestamp"].ToString());
        }

        private AesopFenestra LaunchEngine(string features) => Engine(
            "if \"%1\"==\"version\" goto version",
            "echo %*> \"%~dp0args.txt\"",
            "if \"%2\"==\"--error-file\" echo it stopped: no such method> \"%~3\"",
            "exit /b 1",
            ":version",
            "echo {\"features\":[" + features + "]}");

        [Fact]
        public void AnAppThatCannotStartLeavesItsReasonInTheErrorFile()
        {
            AesopFenestra engine = LaunchEngine("\"error-file\"");
            using (System.Diagnostics.Process p = engine.Launch("p", AndroidSize.Phone, File_("why.txt"))) p.WaitForExit();
            Assert.Contains("--error-file", File.ReadAllText(File_("args.txt")));
            Assert.Equal("it stopped: no such method", AesopFenestraOutput.LaunchError(File.ReadAllText(File_("why.txt"))));
        }

        [Fact]
        public void AnEngineWithoutTheWordIsNotAskedForAnErrorFile()
        {
            AesopFenestra engine = LaunchEngine("");
            using (System.Diagnostics.Process p = engine.Launch("p", AndroidSize.Phone, File_("why.txt"))) p.WaitForExit();
            Assert.DoesNotContain("--error-file", File.ReadAllText(File_("args.txt")));
            Assert.False(File.Exists(File_("why.txt")));
        }

        [Fact]
        public void ASilentRunIsEnded() =>
            Assert.Equal(FDroidResult.Silent, Engine(Forever).RunFDroid(AesopFenestraArgs.FDroidRefresh(), silentMs: 500).Code);

        [Fact]
        public void StopEndsARun()
        {
            using var stop = new System.Threading.CancellationTokenSource();
            FDroidResult r = Engine(Download, Forever).RunFDroid(AesopFenestraArgs.FDroidGet("p"), p => stop.Cancel(), stop.Token, silentMs: 20000);
            Assert.Equal(FDroidResult.Stopped, r.Code);
        }

        [Fact]
        public void AnInstallThatSaysNothingIsEndedByStopOnlyAfterTheLongSilence()
        {
            using var stop = new System.Threading.CancellationTokenSource();
            AesopFenestra engine = Engine(Install, Forever);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // Stop is asked at the first word, but silentMs (300) must not end an install: only Stop after installSilentMs does
            FDroidResult r = engine.RunFDroid(AesopFenestraArgs.FDroidGet("p"), p => stop.Cancel(), stop.Token, silentMs: 300, installSilentMs: 3000);
            Assert.Equal(FDroidResult.Stopped, r.Code);
            Assert.True(clock.ElapsedMilliseconds >= 2500, clock.ElapsedMilliseconds + " ms");
        }

        [Fact]
        public void AnAnswerThatFailedOrCameLateIsNotKeptAsTheEnginesFeatures()
        {
            AesopFenestra engine = new AesopFenestra(File_("wd.cmd"), _temp.Path, TimeSpan.Zero);
            File.WriteAllLines(File_("wd.cmd"), new[]
            {
                "@echo off", "if exist \"%~dp0ready\" goto up", "exit /b 1", ":up", "echo {\"features\":[\"keep-data\"]}",
            });
            Assert.False(engine.Can(AesopFenestraFeature.KeepData));   // Defender was still looking at it
            File.WriteAllText(File_("ready"), "");
            Assert.True(engine.Can(AesopFenestraFeature.KeepData));
        }

        [Fact]
        public void AnInstallIsNeverEndedHalfway()
        {
            using var stop = new System.Threading.CancellationTokenSource();
            AesopFenestra engine = Engine(Install, "ping -n 5 127.0.0.1 >nul", "echo {\"package\":\"p\"}");
            FDroidResult r = engine.RunFDroid(AesopFenestraArgs.FDroidGet("p"), p => stop.Cancel(), stop.Token, silentMs: 3000);   // time to start on a busy PC, and shorter than the install
            Assert.True(r.Ok, r.Code);
        }
    }

    public class AesopFenestraArgsTests
    {
        [Fact]
        public void LaunchGivesTheSizeOnlyWhenAsked()
        {
            Assert.Equal(new[] { "launch", "p" }, AesopFenestraArgs.Launch("p", null));
            Assert.Equal(new[] { "launch", "--size", "tablet", "p" }, AesopFenestraArgs.Launch("p", AndroidSize.Tablet));
            Assert.Equal(new[] { "launch", "--error-file", "f.txt", "p" }, AesopFenestraArgs.Launch("p", null, "f.txt"));
            // 2664C: the place is in device pixels, written the same under every culture (a minus sign too), before the package
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("nb-NO");
            try { Assert.Equal(new[] { "launch", "--size", "phone", "--docked", "-1920,32,367,754", "p" }, AesopFenestraArgs.Launch("p", AndroidSize.Phone, null, (-1920, 32, 367, 754))); }
            finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
            Assert.True(AesopFenestraArgs.Launches("aesopfenestra.exe launch --docked 0,32,367,754 org.example.calc", "org.example.calc"));
            Assert.Equal("large", AesopFenestraArgs.SizeWord(AndroidSize.LargePhone));
            Assert.Equal("phone", AesopFenestraArgs.SizeWord(AndroidSize.Phone));
        }

        [Fact]
        public void UninstallKeepsDataOnlyWhenAsked()
        {
            Assert.Equal(new[] { "uninstall", "--keep-data", "p" }, AesopFenestraArgs.Uninstall("p", true));
            Assert.Equal(new[] { "uninstall", "p" }, AesopFenestraArgs.Uninstall("p", false));
        }

        [Fact]
        public void ListAskForJsonOnlyWhenItCan()
        {
            Assert.Equal(new[] { "list", "--json" }, AesopFenestraArgs.List(true));
            Assert.Equal(new[] { "list" }, AesopFenestraArgs.List(false));
        }

        [Fact]
        public void SearchWordsStayOneArgumentAndAreNeverASwitch()
        {
            Assert.Equal(new[] { "fdroid", "search", "note \"pad\" & co", "--locale", "nb-NO", "--limit", "50" }, AesopFenestraArgs.FDroidSearch(" note \"pad\" & co ", "nb-NO", 50));
            Assert.Equal("limit 1", AesopFenestraArgs.FDroidSearch("--limit 1", "en-US", 50)[2]);
            Assert.Equal(new[] { "fdroid", "search", "--locale", "en-US", "--limit", "50" }, AesopFenestraArgs.FDroidSearch(" - ", "en-US", 50));   // 4232A
        }

        [Fact]
        public void TheProcessThatStartedAnotherIsKnown()   // a boxed app's window is found this way
        {
            using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true });
            try
            {
                Assert.Equal(Environment.ProcessId, Remote.ParentOf(child.Id));
                Assert.NotEqual(child.Id, Remote.ParentOf(Environment.ProcessId));
            }
            finally { child.Kill(); }
        }

        [Fact]
        public void ARunningAppIsKnownByItsCommandLine()
        {
            Assert.True(AesopFenestraArgs.Launches("\"C:\\w\\aesopfenestraw.exe\" --prefix C:\\Roda\\Android launch org.example.calc", "org.example.calc"));
            Assert.True(AesopFenestraArgs.Launches("aesopfenestra.exe launch --size tablet org.example.calc ", "org.example.calc"));
            Assert.False(AesopFenestraArgs.Launches("aesopfenestra.exe launch org.example.calc.pro", "org.example.calc"));
            Assert.False(AesopFenestraArgs.Launches("aesopfenestra.exe launch my.org.example.calc", "org.example.calc"));
            Assert.False(AesopFenestraArgs.Launches("aesopfenestra.exe fdroid get org.example.calc", "org.example.calc"));
            Assert.False(AesopFenestraArgs.Launches(null, "org.example.calc"));
        }

        [Fact]
        public void ShortcutArgumentsNameThePrefixAndTheSize()
        {
            Assert.Equal("--prefix \"C:\\Roda Test\\Android\" launch --size tablet org.example.calc",
                AesopFenestraArgs.ShortcutArguments(@"C:\Roda Test\Android", "org.example.calc", AndroidSize.Tablet));
            Assert.Equal("--prefix C:\\Roda\\Android launch p", AesopFenestraArgs.ShortcutArguments(@"C:\Roda\Android", "p", null));
        }

        [Fact]
        public void QuotingFollowsWindowsRules()
        {
            Assert.Equal("plain", AesopFenestraArgs.Quote("plain"));
            Assert.Equal("\"\"", AesopFenestraArgs.Quote(""));
            Assert.Equal("\"a b\"", AesopFenestraArgs.Quote("a b"));
            Assert.Equal("\"a b\\\\\"", AesopFenestraArgs.Quote("a b\\"));      // a trailing backslash is doubled before the quote
            Assert.Equal("\"say \\\"hi\\\"\"", AesopFenestraArgs.Quote("say \"hi\""));
        }

        [Fact]
        public void ThePackageIsReadBackFromTheArguments()
        {
            Assert.Equal("org.example.calc", AndroidShortcuts.PackageFromArguments(AesopFenestraArgs.ShortcutArguments(@"C:\Roda\Android", "org.example.calc", null)));
            Assert.Equal("org.example.calc", AndroidShortcuts.PackageFromArguments(AesopFenestraArgs.ShortcutArguments(@"C:\Roda\Android", "org.example.calc", AndroidSize.Tablet)));
            Assert.Null(AndroidShortcuts.PackageFromArguments("--verbose"));
            Assert.Null(AndroidShortcuts.PackageFromArguments(null));
        }
    }

    [Collection("Roda drive")]   // reads RodaDrive, which QemuCreateAndDeleteTests moves for a while
    public class AesopFenestraFinderTests
    {
        [Fact]
        public void TheChosenOneComesFirstThenRodasFolderThenPath()
        {
            var c = AesopFenestraFinder.Candidates(@"D:\x\aesopfenestra.exe", @"C:\Roda\AesopFenestra", @"C:\a;;""C:\b c"";").ToList();
            Assert.Equal(new[] { @"D:\x\aesopfenestra.exe", @"C:\Roda\AesopFenestra\aesopfenestra.exe", @"C:\a\aesopfenestra.exe", @"C:\b c\aesopfenestra.exe" }, c);
        }

        [Fact]
        public void FindTakesTheFirstThatExists()
        {
            string rodas = Path.Combine(RodaDrive.AesopFenestra, AesopFenestraFinder.ExeName);
            Assert.Equal(rodas, AesopFenestraFinder.Find(@"D:\gone\aesopfenestra.exe", p => p == rodas));
            Assert.Null(AesopFenestraFinder.Find(null, p => false));
        }

        [Fact]
        public void ShortcutsUseTheWindowlessTwinWhenItIsThere()
        {
            Assert.Equal(@"C:\w\aesopfenestraw.exe", AesopFenestraFinder.ForShortcut(@"C:\w\aesopfenestra.exe", p => p == @"C:\w\aesopfenestraw.exe"));
            Assert.Equal(@"C:\w\aesopfenestra.exe", AesopFenestraFinder.ForShortcut(@"C:\w\aesopfenestra.exe", p => false));
        }

        // TheDownloadIsCheckedAgainstSha256Sums and TheSumsFileIsFoundInTheRelease moved with QemuRelease (10 Dec 2026,
        // Spoke Manager): Aesop Fenestra is fetched by the shared release code, tested in Roda.Settings.Tests/SpokeManagerTests.cs.

        [Fact]
        public void RodasFoldersAreAtTheRoot()
        {
            Assert.Equal(Path.Combine(RodaDrive.Root, "Android"), RodaDrive.Android);
            Assert.Equal(Path.Combine(RodaDrive.Root, "AesopFenestra"), RodaDrive.AesopFenestra);
        }
    }

    [Collection("Roda drive")]
    public class AndroidShortcutTests
    {
        [Fact]
        public void FileNamesAreSafe()
        {
            Assert.Equal("OpenCalc.lnk", AndroidShortcuts.FileNameFor("OpenCalc", "p"));
            Assert.Equal("A B.lnk", AndroidShortcuts.FileNameFor("A: B?", "p"));
            Assert.Equal("p.lnk", AndroidShortcuts.FileNameFor("  ", "p"));
            Assert.Equal("Dots.lnk", AndroidShortcuts.FileNameFor("Dots...", "p"));
        }

        [Fact]
        public void ASecondAppWithTheSameNameGetsItsPackageAdded()
        {
            string Owner(string path) => path.EndsWith("Notes.lnk") ? "org.first" : null;
            Assert.Equal(@"F:\Notes.lnk", AndroidShortcuts.PathFor(@"F:\", "Notes", "org.first", Owner));
            Assert.Equal(@"F:\Notes (org.second).lnk", AndroidShortcuts.PathFor(@"F:\", "Notes", "org.second", Owner));
        }

        [Fact]
        public void TheAppIdIsTheSameForTheShortcutAndTheWindow() =>
            Assert.Equal("Roda.Android.org.example.calc", AndroidShortcuts.AppId("org.example.calc"));

        private static byte[] Png(int w, int h)
        {
            var png = new byte[40];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
            png[16] = (byte)(w >> 24); png[17] = (byte)(w >> 16); png[18] = (byte)(w >> 8); png[19] = (byte)w;
            png[20] = (byte)(h >> 24); png[21] = (byte)(h >> 16); png[22] = (byte)(h >> 8); png[23] = (byte)h;
            return png;
        }

        [Fact]
        public void AnIcoHoldsThePngAsItIs()
        {
            byte[] png = Png(48, 48);
            byte[] ico = AndroidShortcuts.IcoFromPng(png);
            Assert.Equal(22 + png.Length, ico.Length);
            Assert.Equal(1, BitConverter.ToUInt16(ico, 2));     // an icon
            Assert.Equal(1, BitConverter.ToUInt16(ico, 4));     // one image
            Assert.Equal(48, ico[6]);
            Assert.Equal((uint)png.Length, BitConverter.ToUInt32(ico, 14));
            Assert.Equal(22u, BitConverter.ToUInt32(ico, 18));
            Assert.Equal(png, ico.Skip(22).ToArray());
            Assert.Equal(0, AndroidShortcuts.IcoFromPng(Png(256, 256))[6]);   // 256 is written as 0
        }

        [Fact]
        public void TheApkComesFromRodasCommandLine()
        {
            Assert.Equal(@"C:\d\a.apk", AndroidShortcuts.ApkFromCommandLine(new[] { "/add-apk", @"C:\d\a.apk" }));
            Assert.Null(AndroidShortcuts.ApkFromCommandLine(new[] { "/add-apk" }));
            Assert.Null(AndroidShortcuts.ApkFromCommandLine(new[] { "/quit" }));
            Assert.Equal("\"C:\\R\\Roda.exe\" /add-apk \"%1\"", AndroidShortcuts.ApkCommand(@"C:\R\Roda.exe"));
        }

        [Fact]
        public void ProgramsOfAesopFenestraAreNamedByTheirProductAndOthersAreLeftAlone()
        {
            Assert.Equal("Aesop Fenestra", Roda.Common.ProgramNames.OfAesopFenestra(@"C:\Roda\AesopFenestra\aesopfenestraw.exe"));
            Assert.Equal("Aesop Fenestra", Roda.Common.ProgramNames.OfAesopFenestra(@"D:\x\aesopfenestra.exe"));
            Assert.Null(Roda.Common.ProgramNames.OfAesopFenestra(@"C:\Program Files\Chrome\chrome.exe"));
            Assert.Null(Roda.Common.ProgramNames.OfAesopFenestra(null));
        }

        [Fact]
        public void AShortcutIsWrittenFoundAndRemoved()
        {
            using var temp = new TempFolder();
            var app = new AndroidApp { Package = "org.example.calc", Label = "OpenCalc" };
            string exe = Path.Combine(temp.Path, "aesopfenestra.exe");
            File.WriteAllBytes(exe, Array.Empty<byte>());
            string path = AndroidShortcuts.Write(app, exe, @"C:\Roda\Android", AndroidSize.Phone, null, temp.Path);
            Assert.Equal(Path.Combine(temp.Path, "OpenCalc.lnk"), path);
            Assert.True(File.Exists(path));
            Assert.Equal(path, AndroidShortcuts.Find("org.example.calc", temp.Path));
            // written again (a newer version, or another size): the same file, with the new size
            Assert.Equal(path, AndroidShortcuts.Write(app, exe, @"C:\Roda\Android", AndroidSize.Tablet, null, temp.Path));
            Assert.Equal(new[] { AesopFenestraArgs.ShortcutArguments(@"C:\Roda\Android", "org.example.calc", AndroidSize.Tablet) }, AndroidShortcuts.Arguments(temp.Path));
            // 2772A: the Roda folder moved; the prefix in its arguments follows once, and the app is still found
            Assert.Equal(1, AndroidShortcuts.Rebase(@"C:\Roda", @"D:\Roda", temp.Path));
            Assert.Equal(0, AndroidShortcuts.Rebase(@"C:\Roda", @"D:\Roda", temp.Path));
            Assert.Equal("org.example.calc", AndroidShortcuts.PackageOf(path));
            AndroidShortcuts.Remove("org.example.calc", temp.Path);
            Assert.False(File.Exists(path));
            Assert.Null(AndroidShortcuts.Find("org.example.calc", temp.Path));
        }

        // 3910C: web apps are shortcuts in the Start menu folder "Web apps", the same way
        [Fact]
        public void AWebAppShortcutKeepsItsAddressAndWhereItOpens()
        {
            string args = WebAppShortcuts.ArgumentsFor("https://notes.puter.com/", "A \"note\"");
            Assert.Equal("/web-app \"https://notes.puter.com/\" \"A note\"", args);
            Assert.Equal("https://notes.puter.com/", WebAppShortcuts.AddressFromArguments(args));
            Assert.Null(WebAppShortcuts.AddressFromArguments("--verbose"));
            Assert.Null(WebAppShortcuts.AddressFromArguments("/web-app \"file:///C:/secret.txt\" \"x\""));   // only web addresses
            Assert.Null(WebAppShortcuts.AddressFromArguments(null));
        }

        [Fact]
        public void AWebAppShortcutIsWrittenFoundAndMoves()
        {
            using var temp = new TempFolder();
            string exe = Path.Combine(temp.Path, "Roda.exe");
            File.WriteAllBytes(exe, Array.Empty<byte>());
            string path = WebAppShortcuts.Write("Notes", "https://notes.puter.com/", exe, null, temp.Path);
            Assert.Equal(Path.Combine(temp.Path, "Notes.lnk"), path);
            Assert.Equal(path, WebAppShortcuts.Find("https://notes.puter.com/", temp.Path));
            Assert.Equal(path, WebAppShortcuts.Write("Notes", "https://notes.puter.com/", exe, null, temp.Path));   // again: the same file
            // another site with the same name does not take the first one's place
            string other = WebAppShortcuts.Write("Notes", "https://other.example/", exe, null, temp.Path);
            Assert.NotEqual(path, other);
            Assert.Equal(path, WebAppShortcuts.Find("https://notes.puter.com/", temp.Path));
            // the same site again under another name: one entry, the new name
            string renamed = WebAppShortcuts.Write("Notes at work", "https://notes.puter.com/", exe, null, temp.Path);
            Assert.Equal(Path.Combine(temp.Path, "Notes at work.lnk"), renamed);
            Assert.False(File.Exists(path));
            Assert.Equal(renamed, WebAppShortcuts.Find("https://notes.puter.com/", temp.Path));
            // 4223: opened in the browser and back, still the same app
            WebAppShortcuts.SetInBrowser(renamed, true);
            WebAppShortcuts.SetInBrowser(renamed, true);
            Assert.True(WebAppShortcuts.IsInBrowser(renamed));
            Assert.Equal(renamed, WebAppShortcuts.Find("https://notes.puter.com/", temp.Path));
            WebAppShortcuts.SetInBrowser(renamed, false);
            Assert.False(WebAppShortcuts.IsInBrowser(renamed));
            Assert.Equal(2, WebAppShortcuts.Rebase(temp.Path, Path.Combine(temp.Path, "moved"), temp.Path));   // 2772A
        }

        [Fact]
        public void ASpokesShortcutComesWithItFollowsItsProgramAndGoesWithIt()
        {
            using var temp = new TempFolder();
            string path = Path.Combine(temp.Path, "Garrio.lnk"), first = Path.Combine(temp.Path, "Roda.exe"), moved = Path.Combine(temp.Path, "new", "Roda.exe");
            dynamic Read() => ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(path);
            SpokeShortcut.Follow("Garrio", false, first, "/garrio", temp.Path);
            Assert.False(File.Exists(path));
            SpokeShortcut.Follow("Garrio", true, first, "/garrio", temp.Path);
            Assert.Equal((first, "/garrio"), ((string)Read().TargetPath, (string)Read().Arguments));
            SpokeShortcut.Follow("Garrio", true, moved, "/garrio", temp.Path);
            Assert.Equal(moved, (string)Read().TargetPath);
            SpokeShortcut.Follow("Garrio", false, moved, "/garrio", temp.Path);
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void ASitesIconsAreTriedFromItsPageFirst()
        {
            var page = new Uri("https://notes.puter.com/app/");
            string html = "<head><link rel=\"icon\" type=\"image/svg+xml\" href=\"./favicon.svg\" />" +
                          "<link rel='icon' href='/img/tab.png'><link rel=\"apple-touch-icon\" href=\"./apple-touch-icon.png\"/>" +
                          "<link rel=\"icon\" href=\"http://insecure.example/i.png\"><link rel=\"stylesheet\" href=\"/a.css\"></head>";
            Assert.Equal(new[] { "https://notes.puter.com/app/apple-touch-icon.png", "https://notes.puter.com/img/tab.png", "https://notes.puter.com/favicon.ico" },
                         WebAppShortcuts.IconLinks(html, page).Select(u => u.ToString()));
            Assert.Equal(new[] { "https://notes.puter.com/favicon.ico" }, WebAppShortcuts.IconLinks(null, page).Select(u => u.ToString()));
        }

        [Fact]
        public void AWebAppIsNamedAsItsSiteNamesItself()
        {
            var page = new Uri("https://www.example.no/a");
            Assert.Equal("Bob's & Co", WebAppShortcuts.NameFrom("<title>Front page</title><meta content=\"Bob's &amp; Co\" property='og:site_name'>", page));
            Assert.Equal("Yr", WebAppShortcuts.NameFrom("<title>\n Yr \u2013 weather for Norway</title>", page));
            Assert.Equal("example.no", WebAppShortcuts.NameFrom(null, page));
        }

        [Fact]
        public void ASitesIconIsKeptOnlyWhenItIsAnIconOrAPng()
        {
            byte[] ico = new byte[30]; ico[2] = 1;
            Assert.Same(ico, WebAppShortcuts.IconFrom(ico));
            byte[] png = new byte[30]; png[0] = 0x89; png[1] = 0x50; png[2] = 0x4E; png[3] = 0x47; png[19] = 16; png[23] = 16;
            Assert.Equal(new byte[] { 0, 0, 1, 0 }, WebAppShortcuts.IconFrom(png).Take(4));
            Assert.Null(WebAppShortcuts.IconFrom(System.Text.Encoding.ASCII.GetBytes("<html>not found, a page in place of an icon</html>")));
            Assert.Null(WebAppShortcuts.IconFrom(new byte[300 * 1024]));
        }
    }
}
