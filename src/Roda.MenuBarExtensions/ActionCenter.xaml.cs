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
    /// Interaction logic for ActionCenter.xaml
    /// </summary>
    public partial class ActionCenter : UserControl
    {
        private IntPtr _parentHwnd;

        public ActionCenter(IMenuBar host)
        {
            InitializeComponent();
            Roda.Common.FlatMenuButton.Apply(miOpenActionCenter);   // 7 Dec 2026: flat until hovered

            _parentHwnd = host.GetHandle();

            // 2795B: the arrow points the way a click moves the panel
            Loaded += (s, e) => { Roda.Common.StatusColumn.Changed += ShowArrow; ShowArrow(); };
            Unloaded += (s, e) => Roda.Common.StatusColumn.Changed -= ShowArrow;
        }

        private void ShowArrow() => Dispatcher.BeginInvoke(new Action(() =>
        {
            ActionCenterIcon.RenderTransform = new System.Windows.Media.ScaleTransform(Roda.Common.StatusColumn.IsOpen ? -1 : 1, 1);
        }));

        private void miOpenActionCenter_Click(object sender, RoutedEventArgs e)
        {
            // Roda change (5 Dec 2026, 1760A): Roda's own action centre when it runs
            if (Roda.ActionCentre.ActionCentreHost.Instance != null)
            {
                Roda.ActionCentre.ActionCentreHost.Instance.Toggle();
                return;
            }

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