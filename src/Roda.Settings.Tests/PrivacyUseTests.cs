using Microsoft.Win32;
using Roda.Common;
using System;
using System.Linq;
using Xunit;

namespace Roda.Settings.Tests
{
    // 935A, 1303: who uses the microphone or camera, from records shaped like Windows' own.
    public class PrivacyUseTests
    {
        [Fact]
        public void Only_a_started_and_not_stopped_record_is_in_use_and_ordinary_programs_count()
        {
            string path = @"Software\RodaTests\" + Guid.NewGuid().ToString("N");
            try
            {
                using RegistryKey device = Registry.CurrentUser.CreateSubKey(path);
                Record(device, "Stopped.App_x", 5, 9);
                Record(device, "Live.App_x", 5, 0);
                Record(device, "Never.App_x", 0, 0);
                Record(device, @"NonPackaged\C:#Tools#rec.exe", 7, 0);

                Assert.Equal(new[] { "C:#Tools#rec.exe", "Live.App_x" }, PrivacyUse.InUseUnder(device).OrderBy(n => n));
                Assert.Equal("rec", PrivacyUse.ProgramName("C:#Tools#rec.exe"));
                Assert.Equal("Slack", PrivacyUse.ProgramName("91750D7E.Slack_8she8kybcnzg4"));
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
        }

        [Theory]
        [InlineData(PrivacyUse.Camera, "C:#Windows#System32#svchost.exe", true, true)]
        [InlineData(PrivacyUse.Camera, "C:#Windows#System32#svchost.exe", false, false)]
        [InlineData(PrivacyUse.Camera, "C:#Tools#rec.exe", true, false)]
        [InlineData(PrivacyUse.Microphone, "C:#Windows#System32#svchost.exe", true, false)]
        public void Only_the_camera_services_own_record_is_ignored_and_only_while_the_service_is_stopped(
            string device, string record, bool serviceStopped, bool ignored)
        {
            Assert.Equal(ignored, PrivacyUse.LeftOpen(device, record, () => serviceStopped));
        }

        private static void Record(RegistryKey device, string name, long start, long stop)
        {
            using RegistryKey key = device.CreateSubKey(name);
            key.SetValue("LastUsedTimeStart", start, RegistryValueKind.QWord);
            key.SetValue("LastUsedTimeStop", stop, RegistryValueKind.QWord);
        }
    }
}
