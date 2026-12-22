// Roda addition (15 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. Erlend, 15 Dec 2026:
// a button on the top menu bar, left of the desktop chooser, only for remoted users, to get back to the PC they came
// from when the remote session is full screen and mstsc's own pull-down bar does not appear. Desktop build only.
// 22 Dec 2026: three icons in its place (Erlend: "fullscreen/minimize, log out and disconnnect").
#if !RODAPE
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Roda.Common;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class RemoteSessionButtons
    {
        private const int SM_REMOTESESSION = 0x1000;
        private const int CurrentSession = -1;   // WTS_CURRENT_SESSION
        // Spoke-Quadrum opens this channel when it connects (its RemoteWindowChannel); at most 7 characters
        private const string Channel = "RODAWIN";

        /// <summary>Full screen or minimise, sign out, disconnect: in the order they stand on the bar.</summary>
        public MenuItem[] Items { get; }

        public RemoteSessionButtons()
        {
            var window = Button(L("Full screen or minimise"), IconSets.RemoteWindow,
                L("Changes the window this session is shown in, on your own PC: full screen becomes minimised, a window becomes full screen."),
                ToggleClientWindow);
            var signOut = Button(L("Sign out"), IconSets.RemoteSignOut,
                L("Sign out: closes your programs on this PC and ends the session. You are asked first."),
                SystemPower.ShowLogOffConfirmation);
            var disconnect = Button(L("Disconnect"), IconSets.RemoteDisconnect,
                L("Disconnect this remote session and go back to your own PC. Your programs keep running; sign in again to continue."),
                () => WTSDisconnectSession(IntPtr.Zero, CurrentSession, false));
            Items = new[] { window, signOut, disconnect };

            void Refresh()
            {
                bool remote = GetSystemMetrics(SM_REMOTESESSION) != 0;
                signOut.Visibility = disconnect.Visibility = remote ? Visibility.Visible : Visibility.Collapsed;
                // only a client that listens can be told to change its window: Windows' own Remote Desktop cannot
                window.Visibility = remote && OnChannel(_ => { }) ? Visibility.Visible : Visibility.Collapsed;
            }

            // the session can be taken over from another PC, with another program, while the bar stands
            SessionSwitchEventHandler switched = (s, e) => window.Dispatcher.BeginInvoke(new Action(Refresh));
            window.Loaded += (s, e) =>
            {
                SystemEvents.SessionSwitch -= switched;
                SystemEvents.SessionSwitch += switched;
                Refresh();
            };
            window.Unloaded += (s, e) => SystemEvents.SessionSwitch -= switched;
            Refresh();
        }

        private static MenuItem Button(string name, string icon, string about, Action click)
        {
            var item = new MenuItem();
            BarIcons.MakeIconButton(item, name, icon);
            item.ToolTip = about;
            item.Click += (s, e) => click();
            return item;
        }

        private static void ToggleClientWindow() => OnChannel(channel =>
        {
            byte[] message = Encoding.Unicode.GetBytes("window");
            if (!WTSVirtualChannelWrite(channel, message, message.Length, out _))
                ManagedShell.Common.Logging.ShellLogger.Warning($"Remote window: could not send (error {Marshal.GetLastWin32Error()}).");
        });

        /// <summary>Runs <paramref name="use"/> on the client's channel; false when the client has none.</summary>
        private static bool OnChannel(Action<IntPtr> use)
        {
            IntPtr channel = WTSVirtualChannelOpen(IntPtr.Zero, CurrentSession, Channel);
            if (channel == IntPtr.Zero) return false;
            try { use(channel); }
            finally { WTSVirtualChannelClose(channel); }
            return true;
        }

        [DllImport("user32")] private static extern int GetSystemMetrics(int index);
        [DllImport("wtsapi32", SetLastError = true)] private static extern bool WTSDisconnectSession(IntPtr server, int sessionId, bool wait);
        [DllImport("wtsapi32", SetLastError = true)] private static extern IntPtr WTSVirtualChannelOpen(IntPtr server, int sessionId, [MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport("wtsapi32", SetLastError = true)] private static extern bool WTSVirtualChannelWrite(IntPtr channel, byte[] buffer, int length, out int written);
        [DllImport("wtsapi32", SetLastError = true)] private static extern bool WTSVirtualChannelClose(IntPtr channel);
    }
}
#endif
