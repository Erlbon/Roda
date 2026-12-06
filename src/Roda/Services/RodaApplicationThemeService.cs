using Roda.Application.Interfaces;
using Roda.Common;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Extensions.Logging;
using System.Management;
using Roda.SupportingClasses;

namespace Roda.Services
{
    public sealed class RodaApplicationThemeService : IThemeService, IDisposable
    {
        private const string THEME_DEFAULT_FILE = "Default";   // 1868A (6 Dec 2026): Themes\Default.xaml, was Cairo.xaml
        private const string THEME_DEFAULT = "Default";
        private const string THEME_FOLDER = "Themes";
        private const string THEME_EXT = "xaml";

        private static readonly string[] THEME_LOCATIONS = {
            AppDomain.CurrentDomain.BaseDirectory,
            RodaApplication.RodaApplicationDataFolder
        };
        private readonly ILogger<RodaApplicationThemeService> _logger;
        private readonly Settings _settings;
        private RegistryEventWatcher _watcher;

        public RodaApplicationThemeService(ILogger<RodaApplicationThemeService> logger, Settings settings)
        {
            _logger = logger;
            _settings = settings;
            MigrateSettings();
            _settings.PropertyChanged += Settings_PropertyChanged;
        }

        private void MigrateSettings()
        {
            if (_settings.Theme.EndsWith(".xaml"))
            {
                _settings.Theme = _settings.Theme.Replace(".xaml", "");
            }

            // 1868A (6 Dec 2026): the default theme's file was Cairo.xaml, which the list also offered as "Cairo"
            // (the same look as Default); a saved "Cairo" is Default now.
            if (_settings.Theme == "Cairo")
            {
                _settings.Theme = THEME_DEFAULT;
            }
        }

        public void SetThemeFromSettings()
        {
            SetTheme(THEME_DEFAULT);

            if (_settings.Theme != THEME_DEFAULT)
            {
                SetTheme(_settings.Theme);
            }

            SetDarkMode();
        }

        public void SetTheme(string theme)
        {
            string themeFilePath = "";

            if (theme == THEME_DEFAULT)
            {
                RodaApplication.Current.Resources.MergedDictionaries.Clear();
                themeFilePath = Path.ChangeExtension(Path.Combine(THEME_FOLDER, THEME_DEFAULT_FILE), THEME_EXT);
            }
            else
            {
                // RodaPE change (2 Dec 2026, card 428): the "not found" check could never be true (the path of the last
                // location was left in themeFilePath); now a theme found nowhere is logged and skipped.
                bool found = false;
                foreach (var location in THEME_LOCATIONS)
                {
                    themeFilePath = Path.ChangeExtension(Path.Combine(location, THEME_FOLDER, theme), THEME_EXT);

                    if (File.Exists(themeFilePath))
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    ShellLogger.Warning($"ThemeService: theme {theme} not found in {string.Join(" or ", THEME_LOCATIONS)}");
                    return;
                }
            }

            try
            {
                RodaApplication.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(themeFilePath, UriKind.RelativeOrAbsolute)
                });
                CheckForDynamicColor();
            }
            catch (Exception e)
            {
                ShellLogger.Error($"ThemeService: Unable to load theme {theme}: {e.Message}");
            }
        }

        /// <summary>
        /// Looks up the merged dictionaries for the <b>FollowThemeColors</b> boolean value.<br/>
        /// If found, the event watcher is defined and starts looking for changes to the AccentColor<br/>
        /// in the Windows Registry.
        /// </summary>
        private void CheckForDynamicColor()
        {
            bool doesThemeFollowColors = RodaApplication.Current.Resources.MergedDictionaries.Where(d =>
                    d.Contains("FollowThemeColors") && (Boolean)d["FollowThemeColors"]).LongCount() > 0L;

            if (doesThemeFollowColors)
            {
                if (_watcher == null) _watcher = new RegistryEventWatcher(RegistryChangedEvent);
                _watcher.StartWatcher();
            }
            else
            {
                if(_watcher != null ) _watcher.Dispose();
                _watcher = null; // RodaPE change (2 Dec 2026, card 428): a disposed watcher is not reused later
            }
        }

        /// <summary>
        /// Raised by the RegistryEventWatcher.<br/>
        /// Reloads the theme to update the color
        /// </summary>
        /// <param name="sender">The object responsible for raising the event</param>
        /// <param name="e">Additional arguments passed by the event</param>
        private void RegistryChangedEvent(object sender, EventArrivedEventArgs e)
        {
            // RodaPE change (2 Dec 2026, card 428): WMI raises this on a worker thread; the theme is changed on the UI thread
            var app = RodaApplication.Current;
            if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    this.SetThemeFromSettings();
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"ThemeService: reloading the theme after an accent colour change failed: {ex.Message}");
                }
            }));
        }

        public List<string> GetThemes()
        {
            List<string> themes = new List<string>
            {
                THEME_DEFAULT
            };

            foreach (var location in THEME_LOCATIONS)
            {
                string themePath = Path.Combine(location, THEME_FOLDER);
                if (ShellHelper.Exists(themePath))
                {
                    foreach (string subStr in Directory.GetFiles(themePath).Where(s => Path.GetExtension(s).Contains(THEME_EXT)))
                    {
                        string theme = Path.GetFileNameWithoutExtension(subStr);
                        if (!themes.Contains(theme))
                        {
                            themes.Add(theme);
                        }
                    }
                }
            }

            return themes;
        }

        private void SetDarkMode()
        {
            // Enable dark mode support if specified by theme

            if (!EnvironmentHelper.IsWindows10DarkModeSupported)
            {
                return;
            }

            // Unfortunately, the dark mode API does not allow setting this more than once,
            // so once we go dark, there's no going back. As such, there's no reason to
            // specify light mode here for now (as that's the default).
            bool? darkMode = RodaApplication.Current.FindResource("EnableDarkMode") as bool?;
            if (darkMode == true)
            {
                WindowHelper.SetDarkModePreference(NativeMethods.PreferredAppMode.ForceDark);
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName) || e.PropertyName != "Theme")
            {
                return;
            }

            SetThemeFromSettings();
        }

        public void Dispose()
        {
            Dispose(true);
            if(_watcher != null) _watcher.Dispose();
            GC.SuppressFinalize(this);
        }

        // The bulk of the clean-up code is implemented in Dispose(bool)
        private bool _isDisposed;

        private void Dispose(bool disposing)
        {
            if (_isDisposed)
            {
                return;
            }

            if (disposing)
            {
                // free managed resources
                _settings.PropertyChanged -= Settings_PropertyChanged;
            }

            // free native resources if there are any.

            _isDisposed = true;
        }

        ~RodaApplicationThemeService()
        {
            // Finalizer calls Dispose(false)
            Dispose(false);
        }
    }
}