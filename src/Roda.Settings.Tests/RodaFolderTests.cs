using System;
using System.IO;
using System.Linq;
using Roda.Common;
using Roda.Places;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>
    /// 2770A step 1 (12 Dec 2026): every place Roda keeps something is asked of Roda.Places.RodaFolder. Step 1 moves
    /// nothing, so the places are the ones Roda used before; and no code outside Roda.Places may build a Roda folder
    /// from Windows' profile folders itself, so the later steps (the chosen folder, everything in it) change one file.
    /// </summary>
    public class RodaFolderTests
    {
        private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        [Fact]
        public void Step_one_keeps_every_place_where_it_was()
        {
            Assert.Null(RodaFolder.RootOverride);
            Assert.Null(RodaFolder.DataOverride);
            Assert.Equal(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Roda"), RodaFolder.Root);
            Assert.Equal(Path.Combine(Local, "Roda"), RodaFolder.LocalData);
            Assert.Equal(Path.Combine(Roaming, "Roda"), RodaFolder.RoamingData);
            Assert.Equal(Path.Combine(Local, "Roda", "Updates"), RodaFolder.Updates);
            Assert.Equal(Path.Combine(Local, "Roda", "add-apk"), RodaFolder.ApkQueue);
            Assert.Equal(Path.Combine(Local, "Roda", "AiPictures"), RodaFolder.AiPictures);
            Assert.Equal(Path.Combine(Local, "Roda", "Web"), RodaFolder.Web);
            Assert.Equal(Path.Combine(Local, "Roda", "AiClients"), RodaFolder.InLocalData("AiClients"));
            Assert.Equal(Path.Combine(RodaFolder.Root, "Spokes"), RodaFolder.Spokes);   // 2771B
        }

        [Fact]
        public void RodaPaths_asks_RodaFolder()
        {
            Assert.Equal(RodaFolder.LocalData, RodaPaths.DataFolder);
            Assert.Equal(Path.Combine(RodaFolder.LocalData, "settings.json"), RodaPaths.SettingsFile);
            Assert.Equal(Path.Combine(RodaFolder.LocalData, "Logs"), RodaPaths.LogsFolder);
            Assert.Equal(Path.Combine(RodaFolder.RoamingData, "AppConfig.xml"), RodaPaths.AppConfigFile);
            Assert.Equal(Path.Combine(RodaFolder.RoamingData, "StacksConfig.xml"), RodaPaths.StacksConfigFile);
        }

        [Fact]
        public void No_code_builds_a_Roda_folder_in_the_profile_itself()
        {
            string src = AppContext.BaseDirectory;
            while (src != null && !File.Exists(Path.Combine(src, "Roda.sln"))) src = Path.GetDirectoryName(src);
            Assert.NotNull(src);
            string[] bad = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                         && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                         && !f.Contains(".Tests" + Path.DirectorySeparatorChar)
                         && !f.Contains("Roda.Places" + Path.DirectorySeparatorChar))
                .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
                .Where(x => x.line.Contains("\"Roda\"")
                         && (x.line.Contains("SpecialFolder.LocalApplicationData") || x.line.Contains("SpecialFolder.ApplicationData")))
                .Select(x => $"{Path.GetRelativePath(src, x.f)}:{x.i + 1}")
                .ToArray();
            Assert.True(bad.Length == 0, "Ask Roda.Places.RodaFolder instead: " + string.Join(", ", bad));
        }
    }
}
