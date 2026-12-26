using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class LinuxRoomTests
    {
        private static LinuxProgram Prog(string name, string system = "Ubuntu") => new LinuxProgram { Name = name, Distribution = system };

        [Fact]
        public void The_search_matches_the_start_of_each_word_and_the_list_is_by_system_then_name()
        {
            var all = new[] { Prog("LibreOffice Writer"), Prog("Writer Tools", "Debian"), Prog("gedit") };
            Assert.Equal(new[] { "Writer Tools", "LibreOffice Writer" }, LinuxDrawer.Filter(all, "wri").Select(p => p.Name));
            Assert.Equal(new[] { "LibreOffice Writer" }, LinuxDrawer.Filter(all, "libre wri").Select(p => p.Name));
            Assert.Empty(LinuxDrawer.Filter(all, "ice"));
            Assert.Equal(new[] { "Writer Tools", "gedit", "LibreOffice Writer" }, LinuxDrawer.Filter(all, "  ").Select(p => p.Name));
        }

        [Fact]
        public void Ubuntu_is_the_default_entry_of_Microsofts_list_with_the_file_for_this_processor()
        {
            const string list = @"{""ModernDistributions"":{""Ubuntu"":[
                {""Name"":""Ubuntu-24.04"",""Default"":false,""Amd64Url"":{""Url"":""https://example.test/old-amd64.wsl""},""Arm64Url"":{""Url"":""https://example.test/old-arm64.wsl""}},
                {""Name"":""Ubuntu"",""Default"":true,""Amd64Url"":{""Url"":""https://example.test/new-amd64.wsl""},""Arm64Url"":{""Url"":""https://example.test/new-arm64.wsl""}}],
                ""Debian"":[{""Name"":""Debian"",""Default"":true}]}}";
            Assert.Equal(("Ubuntu", "https://example.test/new-amd64.wsl"), LinuxSetupParse.Ubuntu(list, arm64: false));
            Assert.Equal(("Ubuntu", "https://example.test/new-arm64.wsl"), LinuxSetupParse.Ubuntu(list, arm64: true));
            Assert.Equal((null, null), LinuxSetupParse.Ubuntu("not json", arm64: false));
            Assert.Equal((null, null), LinuxSetupParse.Ubuntu(@"{""ModernDistributions"":{}}", arm64: false));
        }

        [Fact]
        public void WSLs_size_is_the_msi_for_this_processor_in_the_latest_release()
        {
            const string release = @"{""assets"":[{""name"":""wsl.3.0.5.0.arm64.msi"",""size"":300},{""name"":""wsl.3.0.5.0.x64.msi"",""size"":367788032},{""name"":""notes.txt"",""size"":5}]}";
            Assert.Equal(367788032L, LinuxSetupParse.WslMsiBytes(release, arm64: false));
            Assert.Equal(300L, LinuxSetupParse.WslMsiBytes(release, arm64: true));
            Assert.Null(LinuxSetupParse.WslMsiBytes(@"{""message"":""rate limit""}", arm64: false));
        }
    }
}
