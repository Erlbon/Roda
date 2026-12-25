// Licensed under the Apache License 2.0, like the rest of this tree. The list of drives and what Take out says (4319C).
using System;
using System.IO;
using System.Linq;
using System.Threading;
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

        private static void Until(Func<bool> so)
        {
            for (int i = 0; i < 1000 && !so(); i++)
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
