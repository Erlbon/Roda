using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class HangDumpTests
    {
        [Fact]
        public void The_newest_three_dumps_stay_and_nothing_else_is_touched()
        {
            using var temp = new TempDir();
            string other = Path.Combine(temp.Path, "other.dmp");
            File.WriteAllText(other, "not ours");
            using var waiting = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true });
            try
            {
                var start = new DateTime(2026, 12, 19, 12, 0, 0);
                string newest = null;
                for (int i = 0; i < 4; i++) newest = HangDump.Write(waiting, temp.Path, start.AddMinutes(i));

                Assert.Equal("MDMP", new string(File.ReadAllText(newest).Take(4).ToArray()));
                Assert.Equal(new[] { "roda-hang-20261219-120100.dmp", "roda-hang-20261219-120200.dmp", "roda-hang-20261219-120300.dmp" },
                    Directory.GetFiles(temp.Path, "roda-hang-*.dmp").Select(Path.GetFileName).OrderBy(n => n));
                Assert.True(File.Exists(other));
            }
            finally { waiting.Kill(); }
        }

        [Fact]
        public void A_process_that_cannot_be_read_yet_is_tried_again()
        {
            using var temp = new TempDir();
            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            // CREATE_SUSPENDED | CREATE_NO_WINDOW: until it is resumed, reading its memory fails
            Assert.True(CreateProcessW(null, new StringBuilder("cmd.exe /c pause"), IntPtr.Zero, IntPtr.Zero, false, 0x4 | 0x08000000,
                IntPtr.Zero, null, ref startup, out ProcessInformation created));
            using var suspended = Process.GetProcessById(created.ProcessId);
            var resume = new Thread(() => { Thread.Sleep(100); ResumeThread(created.Thread); });
            try
            {
                resume.Start();
                string path = HangDump.Write(suspended, temp.Path, new DateTime(2026, 12, 19, 12, 0, 0));

                Assert.Equal("MDMP", new string(File.ReadAllText(path).Take(4).ToArray()));
            }
            finally
            {
                resume.Join();
                suspended.Kill();
                CloseHandle(created.Thread);
                CloseHandle(created.Process);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int Size;
            public IntPtr Reserved, Desktop, Title;
            public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
            public short Show, Reserved2Size;
            public IntPtr Reserved2, Input, Output, Error;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr Process, Thread;
            public int ProcessId, ThreadId;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessW(string app, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
            bool inherit, uint flags, IntPtr environment, string folder, ref StartupInfo startup, out ProcessInformation created);
        [DllImport("kernel32.dll")] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
