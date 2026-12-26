// Licensed under the Apache License 2.0, like the rest of this tree. The list of drives and what Take out says (4319C).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    [Collection("Language shown")]
    public class DriveListTests
    {
        [Fact]
        public void A_drive_that_does_not_answer_holds_up_neither_the_list_nor_the_other_drives()
        {
            using var asleep = new ManualResetEventSlim();
            var list = new DriveList(() => new[] { @"C:\", @"E:\" }, root =>
            {
                if (root == @"E:\") asleep.Wait(TimeSpan.FromSeconds(20));
                return new DriveLine(root) { State = DriveAnswer.Ready };
            });
            string States() => string.Join(" ", list.Drives.Select(d => d.State));
            OnWindowThread(() =>
            {
                list.Read();
                Until(() => States() == "Ready Asked");
                asleep.Set();
                Until(() => States() == "Ready Ready");
            });
        }

        [Fact]
        public void A_letter_that_changes_hands_forgets_the_stick_before_and_a_late_answer_does_not_bring_it_back()
        {
            using var stuck = new ManualResetEventSlim();
            int looks = 0;
            bool late = false;
            var list = new DriveList(() => new[] { @"E:\" }, root =>
            {
                int look = Interlocked.Increment(ref looks);
                if (look == 2)
                {
                    stuck.Wait(TimeSpan.FromSeconds(20));
                    Volatile.Write(ref late, true);
                }
                return new DriveLine(root) { State = DriveAnswer.Ready, Device = "stick " + look };
            });
            string Device() => list.Drives.Single().Device;
            IntPtr about = Marshal.AllocHGlobal(20);   // DEV_BROADCAST_VOLUME: a volume, at E:
            Marshal.WriteInt32(about, 4, 2);
            Marshal.WriteInt32(about, 12, 1 << 4);
            OnWindowThread(() =>
            {
                list.Read();
                Until(() => Device() == "stick 1");
                list.OnDeviceChange(0x8000, about);
                Assert.Null(Device());
                Until(() => Volatile.Read(ref looks) == 2);
                list.OnDeviceChange(0x8000, about);
                Until(() => Device() == "stick 3");
                stuck.Set();
                Until(() => Volatile.Read(ref late));
                Until(() => true, atLeast: 20);
                Assert.Equal("stick 3", Device());
            });
            Marshal.FreeHGlobal(about);
        }

        [Fact]
        public async Task A_drive_that_cannot_be_read_is_unlocked_by_Windows_or_said_no_to_and_never_opened()
        {
            Task<string> Click(int error, List<string> done)
            {
                var drive = new DriveLine(@"E:\") { State = DriveAnswer.Unreadable, Label = "KEY", Error = error };
                return DriveOpen.Open(drive, done.Add, _ => drive, (_, _) => throw new InvalidOperationException(), root => { done.Add("unlock " + root); return true; });
            }
            var done = new List<string>();
            Assert.Null(await Click(DriveLine.Locked, done));
            Assert.Equal(new[] { @"unlock E:\" }, done);
            done.Clear();
            Assert.StartsWith("Windows cannot read \"KEY E:\"", await Click(1005 /* no file system Windows knows */, done));
            Assert.Empty(done);
        }

        [Fact]
        public async Task A_network_drive_that_is_away_is_connected_then_opened_or_Windows_no_is_told()
        {
            Task<string> Click(Func<bool, int> windows, List<string> done)
            {
                bool connected = false;
                DriveLine Look(string root) => new DriveLine(root)
                {
                    Type = DriveType.Network, Label = "Films", State = connected ? DriveAnswer.Ready : DriveAnswer.Unreadable, Error = connected ? 0 : DriveLine.NotConnected,
                };
                int Connect(string letter, bool ask)
                {
                    done.Add($"connect {letter}{(ask ? " and ask" : "")}");
                    int error = windows(ask);
                    connected = error == 0;
                    return error;
                }
                return DriveOpen.Open(Look(@"M:\"), done.Add, Look, Connect, _ => throw new InvalidOperationException());
            }
            var done = new List<string>();
            Assert.Null(await Click(_ => 0, done));
            Assert.Equal(new[] { "connect M:", @"M:\" }, done);
            done.Clear();
            Assert.StartsWith("Windows could not connect \"Films M:\"", await Click(_ => 53 /* no such server */, done));
            Assert.Equal(new[] { "connect M:" }, done);
            done.Clear();
            Assert.Null(await Click(ask => ask ? 1223 /* closed by the user */ : 86 /* wrong password */, done));
            Assert.Equal(new[] { "connect M:", "connect M: and ask" }, done);
        }

        [Fact]
        public void A_network_drive_Windows_remembers_is_in_the_list_once_mounted_or_not() =>
            Assert.Equal(new[] { @"C:\", @"M:\", @"Z:\" }, NetworkDrives.WithRemembered(new[] { @"C:\", @"Z:\" }, new[] { "z", "M" }));

        [Fact]
        public void What_Windows_runs_from_is_not_one_to_take_out_nor_is_another_drive_in_the_same_device()
        {
            string windows = Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\');
            string Find(string letter) => letter == windows || letter == "Y:" ? "a USB disk with Windows" : letter == "Z:" ? "a stick" : null;
            Assert.Null(DriveDevice.Of(windows, Find));
            Assert.Null(DriveDevice.Of("Y:", Find));
            Assert.Equal("a stick", DriveDevice.Of("Z:", Find));
        }

        [Fact]
        public void The_drive_Windows_is_on_answers_and_is_never_one_to_take_out()
        {
            string windows = Path.GetPathRoot(Environment.SystemDirectory);
            OnWindowThread(() =>
            {
                DriveList.Shared.Read();
                DriveLine Own() => DriveList.Shared.Drives.Single(d => d.Root == windows);
                Until(() => Own().State == DriveAnswer.Ready);
                Assert.True(Own().Size > Own().Free);
                Assert.Null(Own().Device);
            });
        }

        [Fact]
        public void A_refusal_names_the_programs_or_says_that_Windows_does_not()
        {
            string Says(bool noRights, int error, params string[] programs) => TakeOut.Refused("KEY", new TakeOutAnswer(false, noRights, error, programs));
            Assert.Contains("Word, Paint has something open", Says(false, 0, "Word", "Paint"));
            Assert.Contains("does not say which program", Says(false, 0));
            Assert.Contains("your account", Says(true, 0x33));
            Assert.Contains("(error 19)", Says(false, 19));
        }

        private static void Until(Func<bool> so, int atLeast = 0)
        {
            for (int i = 0; i < 1000 && (i < atLeast || !so()); i++)
            {
                Thread.Sleep(10);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            }
            Assert.True(so());
        }

        private static void OnWindowThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }
    }
}
