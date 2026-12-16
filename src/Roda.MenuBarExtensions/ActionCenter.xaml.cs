using ManagedShell.Interop;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.Application.Interfaces;
using ManagedShell.Common.Helpers;
using ManagedShell.UWPInterop;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// The bar's button for Windows' own Action Center. Roda's status panel has no button on the bar (3201, 16 Dec 2026):
    /// the pin on its rail and the hot edge open and close it.
    /// </summary>
    public partial class ActionCenter : UserControl
    {
        private IntPtr _parentHwnd;

        public ActionCenter(IMenuBar host)
        {
            InitializeComponent();
            Roda.Common.FlatMenuButton.Apply(miOpenActionCenter);   // 7 Dec 2026: flat until hovered

            _parentHwnd = host.GetHandle();
        }

        private void miOpenActionCenter_Click(object sender, RoutedEventArgs e)
        {
            if (EnvironmentHelper.IsWindows10RS4OrBetter)
            {
                ImmersiveShellHelper.ShowActionCenter();
            }
            else
            {
                ShellHelper.ShowActionCenter();
            }
        }

        private void miOpenActionCenter_MouseEnter(object sender, MouseEventArgs e)
        {
            NativeMethods.SetWindowLong(_parentHwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE, NativeMethods.GetWindowLong(_parentHwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_NOACTIVATE);
        }

        private void miOpenActionCenter_MouseLeave(object sender, MouseEventArgs e)
        {
            NativeMethods.SetWindowLong(_parentHwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE, NativeMethods.GetWindowLong(_parentHwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE) & ~(int)NativeMethods.ExtendedWindowStyles.WS_EX_NOACTIVATE);
        }
    }
}
