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
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Roda.SupportingClasses;

namespace Roda.Services
{
    public sealed class RodaApplicationThemeService : IThemeService, IDisposable
    {
        private const string THEME_DEFAULT = "Default";        // the base layer under every theme (1884A: Roda's shape)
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
#if !RODAPE
            // 1875B 1876A (6 Dec 2026): Windows may have changed mode while Roda was not running
            _windowsLight = WindowsMode.SystemIsLight();
            FollowWindows();
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            // 2033A 2037A (7 Dec 2026): the bars follow the four shares of the day, after Windows' own mode was read.
            // Initial FollowDay() runs in SetThemeFromSettings() after SetIsRodaRunningAsShell() has completed.
            DayClock.Shared.ShareChanged += DayClock_ShareChanged;
            // 1629B (11 Dec 2026): "dark mode on" in the search fields
            LightDarkSwitch.Set = SetLight;
            LightDarkSwitch.IsLight = () => WindowsIsLight;
#endif
            WallpaperLight.Changed += Wallpaper_Changed;
            _settings.PropertyChanged += Settings_PropertyChanged;
            RegisterNewWindowTitleBars();
        }

        private static bool _titleBarHandlerRegistered;

        /// <summary>
        /// Roda change (7 Dec 2026, dark title bars): a bordered window opened after the theme was applied (Settings,
        /// for one) gets the current title bar mode when it loads; SetTitleBars only reaches the windows already open.
        /// _appPartsDark is the mode Roda's open windows and menus are in, so new windows match them.
        /// </summary>
        private void RegisterNewWindowTitleBars()
        {
            if (_titleBarHandlerRegistered) return;
            _titleBarHandlerRegistered = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, e) =>
            {
                if (sender is not Window window || window.WindowStyle == WindowStyle.None) return;
                if (!EnvironmentHelper.IsWindows10DarkModeSupported) return;
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero) WindowsMode.SetTitleBar(hwnd, _appPartsDark);
            }));
        }

        #region Follow Windows' light/dark mode, the light/dark switch (1875B 1876A 1877B 1887C 1892C)

        // Windows mode (SystemUsesLightTheme) as last seen; null where Windows has none (then nothing is followed)
        private bool? _windowsLight;

        /// <summary>
        /// While "Follow Windows' light/dark setting" is on: the theme from the matching list (ThemeWhenDark or
        /// ThemeWhenLight). A saved old name that already stands for that theme is kept as it is.
        /// </summary>
        private void FollowWindows()
        {
            if (!_settings.FollowWindowsMode || _windowsLight == null) return;
            TakeListTheme(_windowsLight.Value);
        }

        private void TakeListTheme(bool windowsLight)
        {
            string wanted = ThemeModes.ThemeFor(windowsLight, _settings.ThemeWhenDark, _settings.ThemeWhenLight, IsPeBuild);
            if (ThemeModes.NeedsChange(_settings.Theme, wanted))
            {
                ShellLogger.Info($"ThemeService: Windows is {(windowsLight ? "light" : "dark")}, theme {wanted}");
                _settings.Theme = wanted;   // Settings_PropertyChanged loads it
            }
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            // Windows' "ImmersiveColorSet" setting change comes as the General category
            if (e.Category != UserPreferenceCategory.General) return;
            var app = RodaApplication.Current;
            app?.Dispatcher.BeginInvoke(new Action(() =>
            {
                bool? light = WindowsMode.SystemIsLight();
                if (light == _windowsLight) return;
                _windowsLight = light;
                try
                {
                    FollowWindows();
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"ThemeService: following Windows' mode failed: {ex.Message}");
                }
            }));
        }

        /// <summary>True while Windows mode is light (or, where Windows has none, while Roda's theme is light).</summary>
        public bool WindowsIsLight => WindowsMode.SystemIsLight() ?? ThemeNames.IsLight(_settings.Theme);

        /// <summary>
        /// 1887C 1892C: the light/dark switch. Windows mode and App mode flip together, and Roda always takes the
        /// matching list's theme, whether or not it follows Windows (the tick only covers changes made elsewhere).
        /// </summary>
        public void SwitchLightDark() => SetLight(!WindowsIsLight);

        /// <summary>The light/dark switch turned one way (1629B: "dark mode on" in the search fields).</summary>
        public void SetLight(bool light)
        {
            if (WindowsMode.Set(light)) _windowsLight = light;
            TakeListTheme(light);
        }

        /// <summary>
        /// 2033A 2037A 2038B: while "Light and dark bars follow the time of day" is on, the day share (10-16) is light
        /// and the other three dark. Like the light/dark switch (1887C), Windows mode and App mode go with it, and Roda
        /// takes the matching list's theme. Never set: on as the shell, off beside Explorer.
        /// </summary>
        private void FollowDay()
        {
            if (!DayCycle.IsOn(_settings.BarsFollowDay, EnvironmentHelper.IsAppRunningAsShell)) return;
            bool light = DayCycle.IsLight(DayClock.Shared.Share);
            if (_windowsLight != null && _windowsLight != light)
            {
                ShellLogger.Info($"ThemeService: {DayCycle.ShareName(DayClock.Shared.Share)}: Windows and Roda go {(light ? "light" : "dark")}");
                if (WindowsMode.Set(light)) _windowsLight = light;
            }
            TakeListTheme(light);
        }

        private void DayClock_ShareChanged(object sender, DayShare share)
        {
            try
            {
                FollowDay();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"ThemeService: following the time of day failed: {ex.Message}");
            }
        }

        #endregion

        private bool _initialDayCycleApplied;

        private void ApplyInitialDayCycleIfNeeded()
        {
            if (_initialDayCycleApplied) return;
            _initialDayCycleApplied = true;
#if !RODAPE
            FollowDay();
#endif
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
            ApplyInitialDayCycleIfNeeded();
            // 2838: safe mode uses the built-in theme and loads nothing from the data folder
            SetTheme(Roda.Common.SafeMode.On ? ThemeNames.Dark : ThemeNames.ToDisplay(_settings.Theme));
        }

        /// <summary>
        /// Loads the base layer (Default.xaml: Roda's shape, the Dark colours), then the theme's file on top (by its
        /// list name or an old saved name: ThemeNames), then the values set in code (the brand, the PE's shadows).
        /// </summary>
        public void SetTheme(string theme)
        {
            string display = ThemeNames.ToDisplay(theme);
            // the open windows hear of the whole theme at once, not of each part of it
            RodaApplication.Current.Resources.BeginInit();
            try { LoadTheme(display); }
            finally { RodaApplication.Current.Resources.EndInit(); }
            CheckForDynamicColor();
            SetDarkMode();
            IconFrame.RefreshAll();
            // Roda change (7 Dec 2026, 2170B): the window icon is the light or dark Roda mark, as the theme is
            bool dark = RodaApplication.Current.TryFindResource("EnableDarkMode") as bool? != false;
            RodaMark.Apply(dark);
#if !RODAPE
            // Roda addition (11 Dec 2026): Roda's mouse cursors, the light or dark ones as the theme is
            RodaCursorService.Apply(_settings, dark, picked: false);
#endif
        }

        private void LoadTheme(string display)
        {
            RodaApplication.Current.Resources.MergedDictionaries.Clear();
            LoadThemeFile(THEME_DEFAULT);
            LoadThemeFile(display);
            // Roda addition (12 Dec 2026): the icons, after the theme, so a change of set shows with the next load
#if RODAPE
            string iconSet = IconSets.Thin;
#else
            string iconSet = _settings.IconSet;
#endif
            IconSets.Load(RodaApplication.Current.Resources, iconSet, THEME_LOCATIONS,
                RodaApplication.Current.TryFindResource("EnableDarkMode") as bool? != false);
            ApplyCodeValues();
        }

        /// <summary>
        /// 1878B 1879B 1880A 1891B: the four surfaces' colour at the theme's see-through step. RodaSurfaceBack is the
        /// background of the action centre, the app bar and RodaBar (RodaBarBack at the step); the menu bar's
        /// MenuBarBackground is set at the step as well, over a clear window. A gradient (Metal) fades as a whole: the brush's opacity.
        /// 2880A 2881A 2882A (12 Dec 2026): MenuDropBack is the ground of the bar's own menus at the step; the boxes in them
        /// stay solid. MenuBackgroundGradient itself stays whole: it is also a text colour on accent buttons.
        /// 4338A (25 Dec 2026): the menus and the open panels (RodaPanelBack) lie over windows, so they are firmer; the bars are
        /// too when a dark theme has a light wallpaper (WallpaperLight).
        /// RodaClockBack is the ground of the time where it lies on the menu bar: the bar's own shows through it, or the two
        /// add up to a darker corner (seen in Glass, 25 Dec 2026). Not quite clear, or the time would take no clicks.
        /// RodaSurfaceBlur says whether the four, and those menus, draw Windows' blur behind them. The PE build stays solid.
        /// </summary>
        private void ApplySeeThrough(ResourceDictionary values)
        {
            SeeThroughStep step = Step;
            bool dark = RodaApplication.Current.TryFindResource("EnableDarkMode") as bool? != false;
            double opacity = ThemeModes.Opacity(step, firm: dark && WallpaperLight.IsLight);
            double over = ThemeModes.Opacity(step, firm: true);
            values["RodaSurfaceBack"] = AtOpacity(RodaApplication.Current.TryFindResource("RodaBarBack") as Brush, opacity);
            values["RodaPanelBack"] = AtOpacity(RodaApplication.Current.TryFindResource("RodaBarBack") as Brush, over);
            values["RodaRailBack"] = AtOpacity(RodaApplication.Current.TryFindResource("RodaRailBase") as Brush, opacity);
            values["MenuDropBack"] = AtOpacity(RodaApplication.Current.TryFindResource("MenuBackgroundGradient") as Brush, over);
            values["RodaClockBack"] = step == SeeThroughStep.Off ? values["RodaSurfaceBack"] : new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            if (step != SeeThroughStep.Off)
            {
                values["MenuBarBackground"] = AtOpacity(RodaApplication.Current.TryFindResource("MenuBarBackground") as Brush, opacity);
                // The menu bar window's own background sits under MenuBarBackground; solid, it would hide the see-through
                // (found in the live test, 6 Dec 2026). The bar's bottom line is the window border and stays solid.
                values["MenuBarWindowStyleBackground"] = Brushes.Transparent;
            }
            values["RodaSurfaceBlur"] = ThemeModes.BlurOn(step, _settings.EnableMenuBarBlur, IsPeBuild);
        }

        private SeeThroughStep Step => IsPeBuild ? SeeThroughStep.Off : ThemeModes.StepFor(_settings.SeeThroughSteps, _settings.Theme);

        /// <summary>4338A: the wallpaper went from dark to light, or back.</summary>
        private void Wallpaper_Changed()
        {
            if (Step != SeeThroughStep.Off) SetThemeFromSettings();
        }

        private static Brush AtOpacity(Brush brush, double opacity)
        {
            if (brush == null) return Brushes.Transparent;
            if (opacity >= 1.0) return brush;
            Brush copy = brush.CloneCurrentValue();
            copy.Opacity = brush.Opacity * opacity;
            copy.Freeze();
            return copy;
        }

        /// <summary>
        /// 1888A 1889A 1890B: what the theme files cannot say. The menu bar's left-most button shows the doorway and the
        /// PE's name when ThemeNames.BrandFor gives one (else the base layer's wheel and "Roda"); the PE build has no
        /// menu shadows (card 445A: WPF draws on the CPU there), the desktop keeps the base layer's.
        /// </summary>
        private void ApplyCodeValues()
        {
            var values = new ResourceDictionary();
            string brand = ThemeNames.BrandFor(_settings.MenuBrandText, _settings.Theme, IsPeBuild);
            if (brand != null)
            {
                values["MenuBrandText"] = brand;
                values["MenuWheelVisibility"] = Visibility.Collapsed;
                values["MenuDoorVisibility"] = Visibility.Visible;
            }
            if (IsPeBuild)
            {
                // The keys are taken out of every loaded theme file: WPF skips a null resource and goes on to the next
                // dictionary down, so an x:Null on top would leave the base layer's shadow in place.
                foreach (var loaded in RodaApplication.Current.Resources.MergedDictionaries)
                {
                    foreach (string key in new[] { "MenuShadow", "MenuShadowBottom", "MenuHeaderShadow" })
                    {
                        loaded.Remove(key);
                    }
                }
            }
            // the colours code gives an icon's drawing: the theme's RodaIconGlyph, else the text colour, amber for one that says
            // something is on, or grey for a quiet one; always defined, so a drawing that points at them keeps its colour when the theme changes while Roda runs
            object glyph = RodaApplication.Current.TryFindResource("RodaIconGlyph");
            values["RodaIconInk"] = glyph ?? RodaApplication.Current.TryFindResource("RodaBarText");
            values["RodaIconAmber"] = glyph ?? RodaApplication.Current.TryFindResource("RodaBarAmber");
            values["RodaIconMuted"] = glyph ?? RodaApplication.Current.TryFindResource("RodaBarMuted");
            ApplySeeThrough(values);
            RodaApplication.Current.Resources.MergedDictionaries.Add(values);
        }

#if RODAPE
        private const bool IsPeBuild = true;
#else
        private const bool IsPeBuild = false;
#endif

        private static bool IsSafeThemeName(string theme) =>
            !string.IsNullOrWhiteSpace(theme)
            && theme != "."
            && theme != ".."
            && theme.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, ':' }) < 0
            && !theme.Contains("..")
            && string.Equals(Path.GetFileName(theme), theme, StringComparison.Ordinal);

        private void LoadThemeFile(string theme)
        {
            string themeFilePath = "";

            if (theme == THEME_DEFAULT)
            {
                themeFilePath = Path.ChangeExtension(Path.Combine(THEME_FOLDER, THEME_DEFAULT), THEME_EXT);
            }
            else
            {
                if (!IsSafeThemeName(theme))
                {
                    ShellLogger.Warning($"ThemeService: refused unsafe theme name {theme}");
                    return;
                }
                // RodaPE change (2 Dec 2026, card 428): the "not found" check could never be true (the path of the last
                // location was left in themeFilePath); now a theme found nowhere is logged and skipped.
                bool found = false;
                foreach (var location in THEME_LOCATIONS)
                {
                    string themeDir = Path.GetFullPath(Path.Combine(location, THEME_FOLDER))
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    string candidate = Path.GetFullPath(Path.ChangeExtension(Path.Combine(themeDir, theme), THEME_EXT));
                    if (!candidate.StartsWith(themeDir, StringComparison.OrdinalIgnoreCase)) continue;
                    themeFilePath = candidate;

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

        /// <summary>
        /// The theme list: Dark, Light, Glass, Metal Light, Metal Dark, then any other theme file, each once (an old
        /// file such as Ianitor.xaml left in Roda's app-data folder folds into its new name; ThemeNames).
        /// </summary>
        public List<string> GetThemes()
        {
            List<string> themes = new List<string>();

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

            return ThemeNames.ListFromFiles(themes);
        }

        // Roda's own Windows parts (menus, title bars) are dark; false = Windows' default (light)
        private bool _appPartsDark;

        /// <summary>
        /// Windows' own parts in Roda (menus, title bars) in the theme's mode (EnableDarkMode). Roda change (6 Dec 2026,
        /// 1877B): Cairo could only go dark, once; Windows 10 1903 and later can switch both ways while Roda runs. Where
        /// Windows cannot go back to light, the action centre asks for a restart.
        /// </summary>
        private void SetDarkMode()
        {
            if (!EnvironmentHelper.IsWindows10DarkModeSupported)
            {
                return;
            }

            bool dark = RodaApplication.Current.TryFindResource("EnableDarkMode") as bool? == true;
            if (dark == _appPartsDark)
            {
                return;
            }

            bool done;
            if (dark)
            {
                // as before (Cairo): ManagedShell's call; then Windows draws the next menu dark
                WindowHelper.SetDarkModePreference(NativeMethods.PreferredAppMode.ForceDark);
                WindowsMode.FlushMenus();
                done = true;
            }
            else
            {
                done = WindowsMode.SetAppParts(false);
            }

            if (done)
            {
                _appPartsDark = dark;
                SetTitleBars(dark);
            }
            else if (!dark)
            {
                AskForRestart();
            }
        }

        private static void SetTitleBars(bool dark)
        {
            foreach (Window window in RodaApplication.Current.Windows)
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero && window.WindowStyle != WindowStyle.None) WindowsMode.SetTitleBar(hwnd, dark);
            }
        }

        /// <summary>1877B: "Restart Roda to finish the light theme", with a Restart button, in the action centre.</summary>
        private static void AskForRestart()
        {
            ShellLogger.Info("ThemeService: Windows cannot switch Roda's menus back to light while it runs; asking for a restart");
#if !RODAPE
            var host = Roda.ActionCentre.ActionCentreHost.Instance;
            if (host == null) return;
            host.Center.Post(new Roda.ActionCentre.Alert
            {
                Key = "theme-restart",
                Source = "Roda",
                Title = "Restart Roda to finish the light theme",
                Message = "This version of Windows keeps Roda's menus dark until Roda starts again.",
                Colour = Roda.ActionCentre.AlertColour.Blue,
                ActionText = "Restart Roda",
                Act = () => RodaApplication.Current?.RestartRoda()
            });
#endif
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            switch (e.PropertyName)
            {
                // 1889A: a new MenuBrandText changes the menu bar's left-most button at once; 1879B 1880A: the
                // see-through step and "Blur behind" too
                case "Theme":
                case "IconSet":
                case "MenuBrandText":
                case "SeeThroughSteps":
                case "EnableMenuBarBlur":
                    SetThemeFromSettings();
                    break;
#if !RODAPE
                // 1875B: ticking "Follow Windows" or changing a list applies the matching list's theme at once
                case "FollowWindowsMode":
                case "ThemeWhenDark":
                case "ThemeWhenLight":
                    FollowWindows();
                    FollowDay();   // 2033A: while the bars follow the day, the share decides, not Windows' mode
                    break;
                case "BarsFollowDay":
                    FollowDay();
                    break;
                // 11 Dec 2026: another set of Roda's mouse cursors, or one's own back
                case "CursorSet":
                    RodaCursorService.Apply(_settings, RodaApplication.Current.TryFindResource("EnableDarkMode") as bool? != false, picked: true);
                    break;
#endif
            }
        }

        public void Dispose()
        {
            WallpaperLight.Changed -= Wallpaper_Changed;
            _settings.PropertyChanged -= Settings_PropertyChanged;
#if !RODAPE
            SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
            DayClock.Shared.ShareChanged -= DayClock_ShareChanged;
#endif
            _watcher?.Dispose();
        }
    }
}