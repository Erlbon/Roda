using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;

namespace Roda.SupportingClasses
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 2170B 2171 Keep as is): the Roda mark in the theme's mode. Roda's windows show the
    /// light mark (ApplicationLight.ico) under a light theme and the dark one (Application.ico) under a dark theme,
    /// in the title bar, the taskbar button and Alt+Tab. Roda.exe's own icon stays the dark mark. A window that sets an
    /// icon of its own keeps it. Both marks are drawn by art\Make-RodaMark.ps1.
    /// </summary>
    public static class RodaMark
    {
        private static ImageSource _dark;
        private static ImageSource _light;
        private static bool _hooked;

        /// <summary>The mode last applied; a window opened later gets it when it loads.</summary>
        public static bool Dark { get; private set; } = true;

        /// <summary>Sets the mode on every open window and, the first time, on every window opened after it.</summary>
        public static void Apply(bool dark)
        {
            Dark = dark;
            if (!_hooked)
            {
                _hooked = true;
                EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(Window_Loaded));
            }

            var app = System.Windows.Application.Current;
            if (app == null) return;
            foreach (Window window in app.Windows)
            {
                SetOn(window);
            }
        }

        private static void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window && e.OriginalSource == window) SetOn(window);
        }

        private static void SetOn(Window window)
        {
            try
            {
                ImageSource dark = _dark ??= Load("Application.ico");
                ImageSource light = _light ??= Load("ApplicationLight.ico");
                ImageSource current = window.Icon;
                // only a window without an icon of its own, or with one of the two marks
                if (current != null && current != dark && current != light) return;
                ImageSource wanted = Dark ? dark : light;
                if (wanted != null && current != wanted) window.Icon = wanted;
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"RodaMark: window icon not set: {ex.Message}");
            }
        }

        private static ImageSource Load(string file)
        {
            try
            {
                var frame = BitmapFrame.Create(new Uri($"pack://application:,,,/Roda;component/{file}", UriKind.Absolute));
                frame.Freeze();
                return frame;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"RodaMark: could not load {file}: {ex.Message}");
                return null;
            }
        }
    }
}
