// Roda addition (15 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. Erlend, 15 Dec 2026:
// a button on the top menu bar, left of the desktop chooser, only for remoted users, to get back to the PC they came
// from when the remote session is full screen and mstsc's own pull-down bar does not appear. Desktop build only.
#if !RODAPE
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class RemoteDisconnectButton
    {
        private const int SM_REMOTESESSION = 0x1000;
        private const int WTS_CURRENT_SESSION = -1;

        public MenuItem Root { get; }

        public RemoteDisconnectButton()
        {
            Root = new MenuItem
            {
                Name = "RemoteDisconnect",
                Header = L("Disconnect"),
                ToolTip = L("Disconnect this remote session and go back to your own PC. Your programs keep running; sign in again to continue."),
                Visibility = GetSystemMetrics(SM_REMOTESESSION) != 0 ? Visibility.Visible : Visibility.Collapsed
            };
            Root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            Root.Click += (s, e) => WTSDisconnectSession(IntPtr.Zero, WTS_CURRENT_SESSION, false);
        }

        [DllImport("user32")] private static extern int GetSystemMetrics(int index);
        [DllImport("wtsapi32", SetLastError = true)] private static extern bool WTSDisconnectSession(IntPtr server, int sessionId, bool wait);
    }
}
#endif
