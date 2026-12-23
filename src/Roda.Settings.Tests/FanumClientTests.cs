// Roda addition (22 Dec 2026): Roda and the fanum.exe in Spokes/Spoke-Fanum understand each other. No screen is taken.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Threading;
using Roda.Common.Fanum;
using Roda.Common.Localization;
using Xunit;

namespace Roda.Settings.Tests
{
    [Collection("Language shown")]
    public class FanumClientTests
    {
        // A one-pixel PNG
        private static readonly byte[] Picture = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

        public FanumClientTests() =>
            FanumProgram.Folder = () => typeof(FanumClientTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "FanumFolder").Value;

        [Fact]
        public void A_grab_Roda_kept_is_saved_and_Fanums_texts_have_Norwegian()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-fanum-" + Guid.NewGuid().ToString("N"));
            FanumEvent ready = null, saved = null;
            int? failed = null;
            var ui = new Thread(() =>
            {
                FanumProgram fanum = null;
                var end = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
                end.Tick += (s, e) => Dispatcher.ExitAllFrames();
                end.Start();
                fanum = new FanumProgram(keys: false, said =>
                {
                    if (said.Event == "ready")
                    {
                        ready = said;
                        fanum.Save(Picture, "Spill æøå", new GrabOptions { After = AfterGrab.CopyOnly, Format = "png", SaveFolder = folder });
                    }
                    if (said.Event == "folder") { saved = said; Dispatcher.ExitAllFrames(); }
                }, code => { failed = code; Dispatcher.ExitAllFrames(); });
                Dispatcher.Run();
                fanum.Stop();
            });
            ui.SetApartmentState(ApartmentState.STA);
            ui.Start();
            ui.Join();
            try
            {
                Assert.Null(failed);
                Assert.Equal(folder, saved?.Folder);
                Assert.EndsWith("Spill æøå.png", Assert.Single(Directory.GetFiles(folder)));
                Assert.False(ready.Keys);
                Assert.NotNull(ready.Readers.List);
                Assert.DoesNotContain(ready.Texts, t => TextsFile.Lookup("nb_NO", t) == null);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
