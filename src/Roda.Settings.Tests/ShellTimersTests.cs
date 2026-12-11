using System;
using System.Reflection;
using System.Windows.Threading;
using ManagedShell.AppBar;
using ManagedShell.WindowsTray;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // 2691A (11 Dec 2026): Roda slows ManagedShell's two 100 ms timers through their private fields. If a ManagedShell
    // update renames or removes one of them, these tests fail, so the update is noticed (and the change looked at)
    // instead of the timers silently going back to 100 ms.
    public class ShellTimersTests
    {
        [Fact]
        public void ManagedShell_hasTheTaskbarMonitorTimerField()
        {
            AssertTimerField(typeof(ExplorerHelper), ShellTimers.TaskbarField);
        }

        [Fact]
        public void ManagedShell_hasTheTrayMonitorTimerField()
        {
            AssertTimerField(typeof(TrayService), ShellTimers.TrayField);
        }

        private static void AssertTimerField(Type type, string name)
        {
            FieldInfo f = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.True(f != null, $"{type.FullName} has no private field '{name}': ManagedShell changed. Check ShellTimers and the upstream note.");
            Assert.Equal(typeof(DispatcherTimer), f.FieldType);
        }

        private sealed class Fake
        {
#pragma warning disable CS0414
            private readonly DispatcherTimer taskbarMonitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            private readonly string notATimer = "x";
#pragma warning restore CS0414
            public TimeSpan Interval => taskbarMonitor.Interval;
        }

        [Fact]
        public void Patch_setsTheInterval()
        {
            var fake = new Fake();
            Assert.True(ShellTimers.Patch(fake, "taskbarMonitor", TimeSpan.FromSeconds(1)));
            Assert.Equal(TimeSpan.FromSeconds(1), fake.Interval);
        }

        [Fact]
        public void Patch_missingField_orWrongType_orNull_isFalseAndDoesNotThrow()
        {
            Assert.False(ShellTimers.Patch(new Fake(), "gone", TimeSpan.FromSeconds(1)));
            Assert.False(ShellTimers.Patch(new Fake(), "notATimer", TimeSpan.FromSeconds(1)));
            Assert.False(ShellTimers.Patch(null, "taskbarMonitor", TimeSpan.FromSeconds(1)));
            Assert.Equal(0, ShellTimers.Slow(null));
        }
    }
}
