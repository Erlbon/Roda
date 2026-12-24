using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;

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

        /// <summary>
        /// 2880A 2881A 2882A (12 Dec 2026): a system menu's pop-up follows "RodaSurfaceBlur" too. Windows blurs the whole
        /// pop-up window and ignores a window region on it (a WPF pop-up with a clear background, seen 13 Dec 2026), so while
        /// the blur is on the frame round the menu loses its shadow margin and the window is the menu; off, the theme's
        /// margin and shadow come back.
        /// </summary>
        public static void UnderMenu(Popup popup, Border menu)
        {
            if (!popup.IsOpen || !(PresentationSource.FromVisual(menu) is HwndSource source)
                || !(VisualTreeHelper.GetParent(menu) is FrameworkElement frame)) return;
            bool on = menu.TryFindResource("RodaSurfaceBlur") is bool b && b;
            try
            {
                if (on)
                {
                    frame.Margin = new Thickness(0);
                    frame.Effect = null;
                }
                else
                {
                    frame.ClearValue(FrameworkElement.MarginProperty);
                    frame.ClearValue(UIElement.EffectProperty);
                }
                WindowHelper.SetWindowBlur(source.Handle, on);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("SurfaceGlass: menu blur not set: " + ex.Message);
            }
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
                ShellLogger.Warning("SurfaceGlass: blur not set: " + ex.Message);
            }
        }
    }
}
