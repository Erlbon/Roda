using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Forms;

namespace Roda.SupportingClasses
{
    /// <summary>
    /// WPF's ShowDialog disables every window on the thread, and Roda's bars and windows share one, so one open dialog
    /// froze the whole shell. A dialog holds only its Owner; one without an Owner holds nothing.
    /// </summary>
    public static class OwnerOnlyDialogs
    {
        // The windows ShowDialog disabled; null on a window that is not a dialog
        private static readonly FieldInfo DisabledByDialog = typeof(Window).GetField("_threadWindowHandles", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Install() =>
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(Release));

        private static void Release(object sender, RoutedEventArgs e)
        {
            var dialog = (Window)sender;
            if (DisabledByDialog?.GetValue(dialog) is not List<IntPtr> disabled) return;
            IntPtr owner = dialog.Owner == null ? IntPtr.Zero : new WindowInteropHelper(dialog.Owner).Handle;
            foreach (var window in disabled)
                if (window != owner) EnableWindow(window, true);
        }

        [DllImport("user32.dll")]
        private static extern bool EnableWindow(IntPtr window, bool enable);
    }

    public static class DialogExtensionMethods
    {
        static DialogExtensionMethods() { }
        
        public static DialogResult SafeShowDialog(this OpenFileDialog openFileDialog)
        {
            DialogResult result;

            try
            {
                result = openFileDialog.ShowDialog();
            }
            catch
            {
                // show retro dialog if the better one fails to load
                openFileDialog.AutoUpgradeEnabled = false;
                result = openFileDialog.ShowDialog();
            }

            return result;
        }
    }
}