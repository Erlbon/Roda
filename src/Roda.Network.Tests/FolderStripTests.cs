// Roda addition (25 Dec 2026, 4313A): the switch for the strip beside Open and Save boxes (FolderStrip.xaml.cs in Roda.MenuBar).
using System;
using System.Linq;
using System.Reflection;
using Roda.Common;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    [Collection(nameof(RailTrayTests))]
    public class FolderStripTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private static bool RodaListens() =>
            ((IntPtr[])typeof(ForegroundEvents).GetField("Hooks", Hidden).GetValue(null)).Any(h => h != IntPtr.Zero);

        [Fact]
        public void Off_closes_the_strip_and_ends_the_watching_but_not_the_front_programs_name_and_on_watches_again() => RailTrayTests.OnSta(() =>
        {
            Action frontProgramsName = () => { };
            ForegroundEvents.Subscribe(frontProgramsName);
            FolderStrip.Watch(true);
            var box = (FileBox)Activator.CreateInstance(typeof(FileBox), Hidden, null, new object[] { IntPtr.Zero, IntPtr.Zero }, null);
            var strip = new FolderStrip(box, Array.Empty<DialogFolder>());
            bool closed = false;
            strip.Closed += (s, e) => closed = true;
            typeof(FolderStrip).GetField("_open", Hidden).SetValue(null, strip);

            FolderStrip.Watch(false);
            FolderStrip.Watch(false);   // every menu bar says so
            Assert.True(closed);
            Assert.True(RodaListens());

            ForegroundEvents.Unsubscribe(frontProgramsName);
            Assert.False(RodaListens());

            FolderStrip.Watch(true);
            Assert.True(RodaListens());
            FolderStrip.Watch(false);
            Assert.False(RodaListens());
        });
    }
}
