// Roda addition (25 Dec 2026, 4254A, 4313A): the strip beside Open and Save boxes (FolderStrip.xaml.cs in Roda.MenuBar): its
// switch, and how a box is told (FileBox.cs in Roda.Common), on a made-up box.
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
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

        [Fact]
        public void A_box_that_gets_its_folder_view_late_is_found_and_the_looking_ends_when_it_is_no_longer_wanted() => RailTrayTests.OnSta(() =>
        {
            IntPtr box = MadeUpOpenBox();
            try
            {
                bool wanted = true;
                Task<FileBox> left = Task.Run(() => FileBox.At(box, () => wanted));
                Assert.False(EndsWithin(left, 300));
                wanted = false;
                Assert.True(EndsWithin(left, 2000));
                Assert.Null(left.Result);

                Task<FileBox> late = Task.Run(() => FileBox.At(box, () => true));
                Assert.False(EndsWithin(late, 300));
                Part("DUIViewWndClassName", box, 0);
                Assert.True(EndsWithin(late, 2000));
                Assert.Equal(box, late.Result?.Window);
            }
            finally { DestroyWindow(box); }
        });

        /// <summary>An Open box as it first comes to the front: the name line is there, the folder view is not. It has no size
        /// and is never activated, so nothing is seen of it, but its parts count as visible.</summary>
        private static IntPtr MadeUpOpenBox()
        {
            var view = new WNDCLASS { Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"), Name = "DUIViewWndClassName" };
            Assert.NotEqual(0, RegisterClass(ref view));
            IntPtr box = CreateWindowEx(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, "#32770", null, WS_POPUP, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            SetWindowPos(box, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            Part("ComboBox", Part("Static", box, 0x47C), 0);   // the combo box makes its own Edit
            return box;
        }

        private static IntPtr Part(string name, IntPtr parent, int id)
        {
            IntPtr part = CreateWindowEx(0, name, null, WS_CHILD | WS_VISIBLE | CBS_DROPDOWN, 0, 0, 0, 0, parent, new IntPtr(id), IntPtr.Zero, IntPtr.Zero);
            Assert.NotEqual(IntPtr.Zero, part);
            return part;
        }

        /// <summary>Waits as a program with a box does: it goes on answering what the box is asked.</summary>
        private static bool EndsWithin(Task task, int ms)
        {
            for (var clock = Stopwatch.StartNew(); !task.IsCompleted && clock.ElapsedMilliseconds < ms; Thread.Sleep(10))
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            return task.IsCompleted;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASS
        {
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string Menu, Name;
        }

        private const uint WS_POPUP = 0x80000000, WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, CBS_DROPDOWN = 0x0002;
        private const uint WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WNDCLASS made);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr id, IntPtr instance, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
    }
}
