// Roda addition (new file, 25 Dec 2026, card 4254A). Licensed under the Apache License 2.0, like the rest of this tree.
// The strip beside another program's Open or Save box, with the folders you work in (DialogFolders). It is there while the
// box is the window in front: ForegroundEvents says so, no timer. A click shows the folder in the box (FileBox); Save or
// Open is left to you.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Interop;

namespace Roda.MenuBar
{
    public partial class FolderStrip : Window
    {
        /// <summary>A folder in words.</summary>
        public sealed class FolderLine
        {
            private readonly DialogFolder _folder;
            public FolderLine(DialogFolder folder) => _folder = folder;
            public string From => DisplayString.Translate(_folder.From);
            public string Path => _folder.Path;
            public string Name => PathNames.LastPart(_folder.Path);
            public string Parent => System.IO.Path.GetDirectoryName(_folder.Path);
            public string Spoken => $"{From}: {Path}";
        }

        private static int _bars;
        private static bool _watching;
        private static IntPtr _front;
        private static FolderStrip _open;

        private readonly FileBox _box;
        private readonly IntPtr _handle;
        private readonly ObjectEvents _boxEvents;
        private bool _going;

        /// <summary>Each menu bar starts it; one strip serves them all.</summary>
        internal static void Start()
        {
            _bars++;
            FollowSetting();
        }

        internal static void Stop()
        {
            _bars--;
            FollowSetting();
        }

        internal static void FollowSetting() => Watch(_bars > 0 && Settings.Instance.EnableFolderStrip);

        internal static void Watch(bool on)
        {
            if (on == _watching) return;
            _watching = on;
            if (on)
            {
                ForegroundEvents.Subscribe(Look);
                return;
            }
            ForegroundEvents.Unsubscribe(Look);
            _open?.Close();
            _front = IntPtr.Zero;
        }

        private static async void Look()
        {
            IntPtr front = GetForegroundWindow();
            if (front == _front) return;
            _front = front;
            _open?.Close();
            if (!FileBox.IsOne(front)) return;

            string lastFromFilesMenu = Settings.Instance.FilesMenuLastFolder;
            FileBox box = await Task.Run(() => FileBox.At(front));
            if (box == null) return;
            string program = System.IO.Path.GetFileName(WindowInterop.GetWindowProcessImagePath(front));
            List<DialogFolder> folders = await DialogFolders.Read(program, DialogFolders.DossierSettings, lastFromFilesMenu);
            // the box can be gone, or have been left and come back to, while its folders were looked at
            if (folders.Count == 0 || _open != null || _front != front || GetForegroundWindow() != front) return;
            _open = new FolderStrip(box, folders);
            _open.Closed += (s, e) => _open = null;
            _open.ShowBesideBox();
        }

        internal FolderStrip(FileBox box, IEnumerable<DialogFolder> folders)
        {
            InitializeComponent();
            _box = box;
            Frame.IconData = "M3 6h6l2 2h10v11H3z";
            Folders.ItemsSource = folders.Select(f => new FolderLine(f)).ToList();

            _handle = new WindowInteropHelper(this).EnsureHandle();
            SetWindowLongPtr(_handle, GWL_EXSTYLE, new IntPtr(GetWindowLongPtr(_handle, GWL_EXSTYLE).ToInt64() | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
            HwndSource.FromHwnd(_handle).AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (message != WM_MOUSEACTIVATE) return IntPtr.Zero;
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            });

            GetWindowThreadProcessId(box.Window, out uint process);
            _boxEvents = new ObjectEvents(EVENT_OBJECT_DESTROY, EVENT_OBJECT_LOCATIONCHANGE, process, false, OnBoxEvent);
            SizeChanged += (s, e) => Place();
            Closed += (s, e) => _boxEvents.Dispose();
        }

        internal void ShowBesideBox()
        {
            Opacity = 0;   // Windows chooses the first place
            Show();
            UpdateLayout();
            Place();
            Opacity = 1;
        }

        private void OnBoxEvent(uint what, IntPtr window)
        {
            if (window != _box.Window) return;
            if (what == EVENT_OBJECT_DESTROY || what == EVENT_OBJECT_HIDE) Close();
            else if (what == EVENT_OBJECT_LOCATIONCHANGE) Place();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            Place();
        }

        /// <summary>Right of the box, else left of it; out of sight while there is room on neither side.</summary>
        private void Place()
        {
            if (!IsLoaded || DwmGetWindowAttribute(_box.Window, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT box, Marshal.SizeOf<RECT>()) != 0) return;
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(_box.Window).WorkingArea;
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            Point? place = WorkAreaFit.Beside(new Rect(new Point(box.Left, box.Top), new Point(box.Right, box.Bottom)),
                new Size(ActualWidth * dpi.DpiScaleX, ActualHeight * dpi.DpiScaleY), new Rect(work.X, work.Y, work.Width, work.Height), 6 * dpi.DpiScaleX);
            Visibility = place == null ? Visibility.Hidden : Visibility.Visible;
            if (place is Point at) SetWindowPos(_handle, IntPtr.Zero, (int)at.X, (int)at.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private async void Folder_Click(object sender, RoutedEventArgs e)
        {
            if (_going) return;
            _going = true;
            Line.Visibility = Visibility.Collapsed;
            string folder = ((FolderLine)((FrameworkElement)sender).DataContext).Path;
            Task<bool> going = Task.Run(() => _box.GoTo(folder));
            // a tenth of a second as a rule; many seconds when the folder's drive is slow or the box asks something
            if (await Task.WhenAny(going, Task.Delay(300)) != going)
            {
                Line.Begin("Going to the folder...");
                Line.Visibility = Visibility.Visible;
            }
            bool went = await going;
            Line.End("The box did not go to that folder.");
            Line.Visibility = went ? Visibility.Collapsed : Visibility.Visible;
            _going = false;
        }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        private const int GWL_EXSTYLE = -20, WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3, DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
        private const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_HIDE = 0x8003, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);
    }
}
