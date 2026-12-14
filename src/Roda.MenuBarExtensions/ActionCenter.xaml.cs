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
            Loaded += (s, e) => { Roda.Common.StatusColumn.Changed += ShowArrow; Follow(true); ShowArrow(); };
            Unloaded += (s, e) => { Roda.Common.StatusColumn.Changed -= ShowArrow; Follow(false); };
        }

        private Roda.ActionCentre.AlertCenter _center;

        // the button can be made before the panel starts: it follows the alert store once the host is there
        private void Follow(bool on)
        {
            Roda.ActionCentre.ActionCentreHost.Started -= OnHostStarted;
            Watch(null);
            if (!on) return;
            Roda.ActionCentre.ActionCentreHost.Started += OnHostStarted;
            Watch(Roda.ActionCentre.ActionCentreHost.Instance?.Center);
        }

        private void OnHostStarted(object sender, EventArgs e)
        {
            Watch(Roda.ActionCentre.ActionCentreHost.Instance?.Center);
            ShowArrow();
        }

        private void Watch(Roda.ActionCentre.AlertCenter center)
        {
            if (_center != null) _center.Changed -= OnCenterChanged;
            _center = center;
            if (_center != null) _center.Changed += OnCenterChanged;
        }

        private void OnCenterChanged(object sender, EventArgs e) => ShowArrow();

        private void ShowArrow() => Dispatcher.BeginInvoke(new Action(() =>
        {
            bool open = Roda.Common.StatusColumn.IsOpen;
            ActionCenterIcon.RenderTransform = new System.Windows.Media.ScaleTransform(open ? -1 : 1, 1);
            Roda.ActionCentre.AlertMark mark = open || _center == null ? Roda.ActionCentre.AlertMark.None : _center.Mark;
            AlertDot.Visibility = mark == Roda.ActionCentre.AlertMark.None ? Visibility.Collapsed : Visibility.Visible;
            AlertDot.Fill = Roda.ActionCentre.AlertItem.ColourBrush(mark == Roda.ActionCentre.AlertMark.Urgent ? Roda.ActionCentre.AlertColour.Red : Roda.ActionCentre.AlertColour.Blue);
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