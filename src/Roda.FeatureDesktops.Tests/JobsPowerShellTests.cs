// Roda addition (new file, 26 Dec 2026). Licensed under the Apache License 2.0.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Roda.Ai;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    /// <summary>The Code room's jobs run in PowerShell 7: without it, the Jobs list offers to install it and then starts them.</summary>
    [Collection("Application")]
    public class JobsPowerShellTests
    {
        [Theory]
        [InlineData("$null", JobsButton.NeedsPowerShell)]
        [InlineData("'pwsh.exe'", "The dispatcher could not be changed: refused")]
        public async Task The_answer_follows_Struos_own_search_for_PowerShell(string found, string answer)
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-struo's-" + Guid.NewGuid().ToString("N"));
            var before = FeatureDesktopHost.PartProgram;
            try
            {
                Directory.CreateDirectory(Path.Combine(folder, "dispatcher"));
                File.WriteAllText(Path.Combine(folder, "dispatcher", "common.ps1"), "function Find-Pwsh { return " + found + " }");
                File.WriteAllText(Path.Combine(folder, "dispatcher", "install.ps1"), "[Console]::Error.WriteLine('refused'); exit 1");
                FeatureDesktopHost.PartProgram = (id, file) => Path.Combine(folder, file);
                Assert.Equal(answer, await FeatureDesktopHost.AiDispatcherChange(install: true));
            }
            finally
            {
                FeatureDesktopHost.PartProgram = before;
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void The_list_offers_to_install_it_and_then_starts_the_jobs() => DataRoomTests.OnSta(() =>
        {
            DataRoomTests.UseTheme();
            bool there = false, installs = false;
            int registered = 0;
            var jobs = new JobsButton
            {
                DispatcherChange = install =>
                {
                    if (!there) return Task.FromResult(JobsButton.NeedsPowerShell);
                    registered++;
                    return Task.FromResult<string>(null);
                },
                InstallPowerShell = () => Task.FromResult(there = installs),
            };
            jobs.Show(new JobQueueSnapshot());
            jobs.Build();   // the list as a click opens it, without its window on the screen

            Press(jobs, "Start it");
            Press(jobs, "Yes");
            Assert.Contains(JobsButton.NeedsPowerShell, Words(jobs));
            Press(jobs, "Install PowerShell 7");   // stopped, or no at Windows' prompt: it is offered again
            Assert.Contains("PowerShell 7 was not installed.", Words(jobs));
            Assert.Equal(0, registered);

            installs = true;
            Press(jobs, "Install PowerShell 7");
            Assert.Equal(1, registered);
            Assert.DoesNotContain("Install PowerShell 7", Words(jobs));
        });

        private static void Press(JobsButton jobs, string label) =>
            Parts(jobs).OfType<Button>().Single(b => b.Content is TextBlock t && t.Text == label).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        private static List<string> Words(JobsButton jobs) => Parts(jobs).OfType<TextBlock>().Select(t => t.Text).ToList();

        private static IEnumerable<DependencyObject> Parts(DependencyObject under) => LogicalTreeHelper.GetChildren(under).OfType<DependencyObject>()
            .SelectMany(child => Parts(child).Prepend(child));
    }
}
#endif
