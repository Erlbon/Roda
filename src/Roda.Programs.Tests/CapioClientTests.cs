// Roda addition (23 Dec 2026): Roda and the capio.exe in Spokes/Spoke-Capio understand each other. Nothing is installed.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Roda.Programs;
using Xunit;

namespace Roda.Programs.Tests
{
    public sealed class CapioClientTests : IDisposable
    {
        private readonly string _state = Path.Combine(Path.GetTempPath(), "roda-capio-" + Guid.NewGuid().ToString("N"));

        public CapioClientTests()
        {
            Environment.SetEnvironmentVariable("CAPIO_STATE_DIR", _state);
            CapioClient.Folder = () => typeof(CapioClientTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "CapioFolder").Value;
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("CAPIO_STATE_DIR", null);
            if (Directory.Exists(_state)) Directory.Delete(_state, true);
        }

        // what Capio wrote down
        private string Kept => string.Concat(Directory.GetFiles(_state).Select(File.ReadAllText));

        [Fact]
        public async Task A_program_is_held_in_each_way_and_let_go()
        {
            var key = new PackageKey("winget", "Mozilla.Firefox");
            await CapioClient.HoldAsync(key, skipVersion: "146.0");
            Assert.Contains("146.0", Kept);
            await CapioClient.HoldAsync(key, until: new DateOnly(2099, 1, 31));
            Assert.Contains("2099-01-31", Kept);
            Assert.DoesNotContain("146.0", Kept);
            await CapioClient.HoldAsync(key);
            Assert.Contains("Mozilla.Firefox", Kept);
            Assert.DoesNotContain("2099-01-31", Kept);
            await CapioClient.UnholdAsync(key);
            Assert.DoesNotContain("Mozilla.Firefox", Kept);
        }

        [Fact]
        public async Task An_install_that_no_manager_can_start_comes_back_as_failed()
        {
            OperationResult r = await CapioClient.RunAsync(ProgramOperation.Install(new ProgramEntry { Id = "No.Such.Program", Source = "nosuchsource" }));

            Assert.Equal((OperationKind.Install, OperationOutcome.Failed, "nosuchsource", "No.Such.Program"), (r.Kind, r.Outcome, r.Source, r.Id));
            Assert.False(r.Succeeded || r.NeedsAdministrator);
            Assert.NotEmpty(r.Message);
        }

        [Fact]
        public void Updates_and_errors_are_read_and_fields_Roda_does_not_know_are_passed_over()
        {
            CapioAnswer answer = CapioClient.Parse("""
                { "schema": 1, "command": "updates", "ok": true, "newer": {}, "warnings": ["w"], "items": [
                  { "manager": "pinget", "source": "winget", "id": "A.B", "name": "B", "installedVersion": "1", "availableVersion": "2",
                    "localId": "ARP\\B", "match": "nameOnly", "hold": { "source": "winget", "id": "A.B", "kind": "always", "text": "held" } } ] }
                """);

            Package p = Assert.Single(answer.Items);
            Assert.Equal((new PackageKey("winget", "A.B"), "1", "2", MatchConfidence.NameOnly, "held"), (p.Key, p.InstalledVersion, p.AvailableVersion, p.Match, p.Hold.Text));
            Assert.Equal("no route", Assert.Throws<InvalidOperationException>(() => CapioClient.Parse("""{ "ok": false, "error": "no route" }""")).Message);
        }
    }
}
