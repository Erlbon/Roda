using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Xunit;

namespace Roda.Search.Tests
{
    /// <summary>
    /// Starts the real RodaSearchHost.exe with no drives ("--drives -", so it reads no volume and needs no rights) and
    /// talks to it over the per-user pipe: status, a search, and stop.
    /// </summary>
    public class HostPipeTests
    {
        [Fact]
        public void HostAnswersOnThePipeAndStops()
        {
            string exe = Path.Combine(AppContext.BaseDirectory, "RodaSearchHost.exe");
            Assert.True(File.Exists(exe), "RodaSearchHost.exe is not beside the tests");
            using var host = Process.Start(new ProcessStartInfo(exe, "--drives -") { UseShellExecute = false });
            try
            {
                PipeResponse status = null;
                for (int i = 0; i < 40 && status == null; i++)
                {
                    status = SearchPipe.Ask(new PipeRequest { Op = "status" });
                    if (status == null) Thread.Sleep(100);
                }
                Assert.NotNull(status);
                Assert.Empty(status.Drives);

                var search = SearchPipe.Ask(new PipeRequest { Op = "search", Query = new SearchQuery { Text = "anything", IncludeDeleted = true } });
                Assert.NotNull(search?.Result);
                Assert.Empty(search.Result.Hits);

                SearchPipe.Ask(new PipeRequest { Op = "stop" });
                Assert.True(host.WaitForExit(5000), "the host did not stop");
            }
            finally
            {
                if (!host.HasExited) host.Kill();
            }
        }
    }
}
