using System;
using System.Windows;
using System.Windows.Interop;
using ManagedShell.Common.Helpers;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1878B 1880A): blur behind a see-through surface (the action centre, the app bar, the
    /// menu bar). Roda's theme service sets the resource "RodaSurfaceBlur" (true while the theme is see-through and
    /// "Blur behind" is on) and "RodaSurfaceBack" (the surfaces' colour at the see-through step); a window that follows
    /// them switches Windows' blur-behind on and off with the resource.
    /// </summary>
    public static class SurfaceGlass
    {
        private static readonly DependencyProperty BlurProperty = DependencyProperty.RegisterAttached(
            "Blur", typeof(bool), typeof(SurfaceGlass), new PropertyMetadata(false, OnBlurChanged));

        private static readonly DependencyProperty ApplyProperty = DependencyProperty.RegisterAttached(
            "Apply", typeof(Action<bool>), typeof(SurfaceGlass), new PropertyMetadata(null));

        /// <summary>
        /// The window follows "RodaSurfaceBlur". <paramref name="apply"/> switches the blur (an app bar's own SetBlur);
        /// without it Windows' blur-behind is set on the window's handle.
        /// </summary>
        public static void Follow(Window window, Action<bool> apply = null)
        {
            window.SetValue(ApplyProperty, apply);
            window.SetResourceReference(BlurProperty, "RodaSurfaceBlur");
            window.SourceInitialized += (s, e) => Set(window);
        }

        private static void OnBlurChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is Window w) Set(w);
        }

        private static void Set(Window w)
        {
            bool on = w.GetValue(BlurProperty) is bool b && b;
            try
            {
                if (w.GetValue(ApplyProperty) is Action<bool> apply)
                {
                    if (new WindowInteropHelper(w).Handle != IntPtr.Zero) apply(on);
                    return;
                }
                IntPtr hwnd = new WindowInteropHelper(w).Handle;
                if (hwnd != IntPtr.Zero) WindowHelper.SetWindowBlur(hwnd, on);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("SurfaceGlass: blur not set: " + ex.Message);
            }
        }
    }
}
