using System;
using System.Diagnostics;
using System.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>Card 2822: the watchdog follows only the process that holds Roda's single-instance name and runs
    /// from the watchdog's own folder.</summary>
    public class MutexOwnerTests
    {
        private static string NewName() => "Roda.Tests.MutexOwner." + Guid.NewGuid().ToString("N");

        [Fact]
        public void The_process_that_holds_the_mutex_is_named()
        {
            string name = NewName();
            using var mutex = new Mutex(true, name, out bool made);
            Assert.True(made);
            Assert.Equal(Environment.ProcessId, MutexOwner.ProcessId(name));
            mutex.ReleaseMutex();
        }

        [Fact]
        public void A_mutex_nobody_holds_has_no_owner()
        {
            string name = NewName();
            using var mutex = new Mutex(false, name);
            Assert.Equal(0, MutexOwner.ProcessId(name));   // made, never taken: what /quit's copy does before it waits

            mutex.WaitOne();
            Assert.Equal(Environment.ProcessId, MutexOwner.ProcessId(name));
            mutex.ReleaseMutex();
            Assert.Equal(0, MutexOwner.ProcessId(name));   // let go again
        }

        [Fact]
        public void A_mutex_that_does_not_exist_has_no_owner()
        {
            Assert.Equal(0, MutexOwner.ProcessId(NewName()));
        }

        [Fact]
        public void The_program_path_of_this_process_is_found()
        {
            Assert.Equal(Environment.ProcessPath, MutexOwner.ProgramPath(Environment.ProcessId), ignoreCase: true);
            Assert.Null(MutexOwner.ProgramPath(-1));
        }

        [Theory]
        [InlineData(@"C:\Roda\Roda.exe", @"C:\Roda\Roda.exe", true)]
        [InlineData(@"C:\Roda\Roda.exe", @"c:\roda\RODA.EXE", true)]
        [InlineData(@"C:\Roda\Other.exe", @"C:\Roda\Roda.exe", true)]
        [InlineData(@"C:\Roda\sub\..\Roda.exe", @"C:\Roda\Roda.exe", true)]
        [InlineData(@"C:\Elsewhere\Roda.exe", @"C:\Roda\Roda.exe", false)]
        [InlineData(@"C:\Roda\sub\Roda.exe", @"C:\Roda\Roda.exe", false)]
        [InlineData(null, @"C:\Roda\Roda.exe", false)]
        [InlineData(@"C:\Roda\Roda.exe", "", false)]
        public void Same_folder(string a, string b, bool same)
        {
            Assert.Equal(same, MutexOwner.SameFolder(a, b));
        }

        [Fact]
        public void Only_another_process_from_the_same_folder_is_the_real_instance()
        {
            const string own = @"C:\Roda\Roda.exe";
            Assert.Equal(42, MutexOwner.RealInstance(42, 7, @"C:\Roda\Roda.exe", own));
            Assert.Equal(0, MutexOwner.RealInstance(0, 7, null, own));                          // nobody holds the name
            Assert.Equal(0, MutexOwner.RealInstance(7, 7, own, own));                           // the watchdog itself
            Assert.Equal(0, MutexOwner.RealInstance(42, 7, @"C:\Temp\Roda.exe", own));          // a program named Roda from elsewhere
            Assert.Equal(0, MutexOwner.RealInstance(42, 7, null, own));                         // ended, or may not be asked
        }
    }
}
