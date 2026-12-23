// Tests for the Android room's engine side (10 Dec 2026, ROADMAP 3ad): reading WineDroid's answers, the command lines
// Roda gives it, finding winedroid.exe, and the Start menu shortcuts' names, icons and arguments. No WineDroid is
// started and no window is shown; the one real shortcut is written in the test's own temp folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class WineDroidOutputTests
    {
        [Fact]
        public void TextListIsRead()
        {
            string text = "org.example.calc\n  launch activity: org.example.calc.Main\n  source: C:\\x\\apps\\org.example.calc\\source.apk\n  size: 12345 bytes\n" +
                          "com.other\r\n  launch activity: com.other.A\r\n  size: 7 bytes\r\n";
            List<AndroidApp> apps = WineDroidOutput.ParseListText(text);
            Assert.Equal(2, apps.Count);
            Assert.Equal("org.example.calc", apps[0].Package);
            Assert.Equal("org.example.calc.Main", apps[0].LaunchActivity);
            Assert.Equal(12345, apps[0].SourceSize);
            Assert.Equal("org.example.calc", apps[0].DisplayName);   // no label in the text list
            Assert.Equal(7, apps[1].SourceSize);
        }

        [Fact]
        public void NoPackagesIsAnEmptyList() => Assert.Empty(WineDroidOutput.ParseListText("no packages installed\n"));

        [Fact]
        public void JsonListIsRead()
        {
            string json = "[{\"package\":\"org.example.calc\",\"label\":\"OpenCalc\",\"version_name\":\"3.2.0\",\"version_code\":42," +
                          "\"launch_activity\":\"org.example.calc.Main\",\"source_size\":100,\"data_size\":5},{\"label\":\"no package\"}]";
            List<AndroidApp> apps = WineDroidOutput.ParseListJson(json);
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
            AndroidApp a = Assert.Single(WineDroidOutput.ParseListJson("[{\"package\":\"p\"}]"));
            Assert.Equal(-1, a.DataSize);
        }

        [Fact]
        public void TextIsNotAJsonList() => Assert.Null(WineDroidOutput.ParseListJson("org.example.calc\n  size: 1 bytes"));

        [Fact]
        public void InspectJsonIsRead()
        {
            AndroidApp a = WineDroidOutput.ParseInspectJson("{\"package\":\"p\",\"label\":\"P\",\"version_name\":\"1.0\",\"signer_sha256\":\"ab\"}");
            Assert.Equal("P", a.Label);
            Assert.Equal("ab", a.SignerSha256);
            Assert.Null(WineDroidOutput.ParseInspectJson("error: no such file"));
        }

        [Fact]
        public void FeaturesAreRead()
        {
            var f = WineDroidOutput.ParseFeatures("{\"version\":\"0.2.0\",\"features\":[\"prefix\",\"list-json\",\"keep-data\"]}");
            Assert.Contains(WineDroidFeature.ListJson, f);
            Assert.Contains(WineDroidFeature.KeepData, f);
            Assert.DoesNotContain(WineDroidFeature.Size, f);
            Assert.Equal("0.2.0", WineDroidOutput.ParseVersion("{\"version\":\"0.2.0\",\"features\":[]}"));
        }

        [Fact]
        public void AnOlderWineDroidHasNoFeatures()
        {
            Assert.Empty(WineDroidOutput.ParseFeatures("error: version is not an APK"));
            Assert.Empty(WineDroidOutput.ParseFeatures(""));
            Assert.Null(WineDroidOutput.ParseVersion(null));
        }
    }

    public class WineDroidArgsTests
    {
        [Fact]
        public void LaunchGivesTheSizeOnlyWhenAsked()
        {
            Assert.Equal(new[] { "launch", "p" }, WineDroidArgs.Launch("p", null));
            Assert.Equal(new[] { "launch", "--size", "tablet", "p" }, WineDroidArgs.Launch("p", AndroidSize.Tablet));
            Assert.Equal("large", WineDroidArgs.SizeWord(AndroidSize.LargePhone));
            Assert.Equal("phone", WineDroidArgs.SizeWord(AndroidSize.Phone));
        }

        [Fact]
        public void UninstallKeepsDataOnlyWhenAsked()
        {
            Assert.Equal(new[] { "uninstall", "--keep-data", "p" }, WineDroidArgs.Uninstall("p", true));
            Assert.Equal(new[] { "uninstall", "p" }, WineDroidArgs.Uninstall("p", false));
        }

        [Fact]
        public void ListAskForJsonOnlyWhenItCan()
        {
            Assert.Equal(new[] { "list", "--json" }, WineDroidArgs.List(true));
            Assert.Equal(new[] { "list" }, WineDroidArgs.List(false));
        }

        [Fact]
        public void ShortcutArgumentsNameThePrefix()
        {
            Assert.Equal("--prefix \"C:\\Roda Test\\Android\" launch org.example.calc",
                WineDroidArgs.ShortcutArguments(@"C:\Roda Test\Android", "org.example.calc"));
            Assert.Equal("--prefix C:\\Roda\\Android launch p", WineDroidArgs.ShortcutArguments(@"C:\Roda\Android", "p"));
        }

        [Fact]
        public void QuotingFollowsWindowsRules()
        {
            Assert.Equal("plain", WineDroidArgs.Quote("plain"));
            Assert.Equal("\"\"", WineDroidArgs.Quote(""));
            Assert.Equal("\"a b\"", WineDroidArgs.Quote("a b"));
            Assert.Equal("\"a b\\\\\"", WineDroidArgs.Quote("a b\\"));      // a trailing backslash is doubled before the quote
            Assert.Equal("\"say \\\"hi\\\"\"", WineDroidArgs.Quote("say \"hi\""));
        }

        [Fact]
        public void ThePackageIsReadBackFromTheArguments()
        {
            Assert.Equal("org.example.calc", AndroidShortcuts.PackageFromArguments(WineDroidArgs.ShortcutArguments(@"C:\Roda\Android", "org.example.calc")));
            Assert.Null(AndroidShortcuts.PackageFromArguments("--verbose"));
            Assert.Null(AndroidShortcuts.PackageFromArguments(null));
        }
    }

    [Collection("Roda drive")]   // reads RodaDrive, which QemuCreateAndDeleteTests moves for a while
    public class WineDroidFinderTests
    {
        [Fact]
        public void TheChosenOneComesFirstThenRodasFolderThenPath()
        {
            var c = WineDroidFinder.Candidates(@"D:\x\winedroid.exe", @"C:\Roda\WineDroid", @"C:\a;;""C:\b c"";").ToList();
            Assert.Equal(new[] { @"D:\x\winedroid.exe", @"C:\Roda\WineDroid\winedroid.exe", @"C:\a\winedroid.exe", @"C:\b c\winedroid.exe" }, c);
        }

        [Fact]
        public void FindTakesTheFirstThatExists()
        {
            string rodas = Path.Combine(RodaDrive.WineDroid, WineDroidFinder.ExeName);
            Assert.Equal(rodas, WineDroidFinder.Find(@"D:\gone\winedroid.exe", p => p == rodas));
            Assert.Null(WineDroidFinder.Find(null, p => false));
        }

        [Fact]
        public void ShortcutsUseTheWindowlessTwinWhenItIsThere()
        {
            Assert.Equal(@"C:\w\winedroidw.exe", WineDroidFinder.ForShortcut(@"C:\w\winedroid.exe", p => p == @"C:\w\winedroidw.exe"));
            Assert.Equal(@"C:\w\winedroid.exe", WineDroidFinder.ForShortcut(@"C:\w\winedroid.exe", p => false));
        }

        // TheDownloadIsCheckedAgainstSha256Sums and TheSumsFileIsFoundInTheRelease moved with QemuRelease (10 Dec 2026,
        // Spoke Manager): WineDroid is fetched by the shared release code, tested in Roda.Settings.Tests/SpokeManagerTests.cs.

        [Fact]
        public void RodasFoldersAreAtTheRoot()
        {
            Assert.Equal(Path.Combine(RodaDrive.Root, "Android"), RodaDrive.Android);
            Assert.Equal(Path.Combine(RodaDrive.Root, "WineDroid"), RodaDrive.WineDroid);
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
        public void AShortcutIsWrittenFoundAndRemoved()
        {
            using var temp = new TempFolder();
            var app = new AndroidApp { Package = "org.example.calc", Label = "OpenCalc" };
            string exe = Path.Combine(temp.Path, "winedroid.exe");
            File.WriteAllBytes(exe, Array.Empty<byte>());
            string path = AndroidShortcuts.Write(app, exe, @"C:\Roda\Android", null, temp.Path);
            Assert.Equal(Path.Combine(temp.Path, "OpenCalc.lnk"), path);
            Assert.True(File.Exists(path));
            Assert.Equal(path, AndroidShortcuts.Find("org.example.calc", temp.Path));
            Assert.Equal(new[] { "org.example.calc" }, AndroidShortcuts.Packages(temp.Path));
            // written again (a newer version): the same file
            Assert.Equal(path, AndroidShortcuts.Write(app, exe, @"C:\Roda\Android", null, temp.Path));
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
