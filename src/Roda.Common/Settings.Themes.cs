namespace Roda.Common
{
    // Roda addition (6 Dec 2026): the theme settings (1873-1892), in a file of their own so the menu bar's and the
    // clock's settings (Settings.cs, Settings.MenuBarClock.cs) and these never meet. Theme itself stays in Settings.cs
    // and keeps the old names (ThemeNames).
    public partial class Settings
    {
        #region Menu bar brand (1888A, 1889A)

        // The PE's name on the menu bar's left-most button, written by Ianitor ("IanitorPE"): with a name, the button
        // shows the doorway and that name. Empty = Roda's button (the wheel and "Roda"). Null = never written (not in
        // settings.json): then the PE build keeps "IanitorPE" while the saved theme is one of Ianitor's (the bridge).
        private string _menuBrandText;
        public string MenuBrandText
        {
            get => _menuBrandText;
            set => Set(ref _menuBrandText, value);
        }

        #endregion

        #region Follow Windows' light/dark mode (1875B 1876A 1892C)

        // Off by default. On: when Windows mode (the taskbar and Start) changes, Roda takes the theme from the matching
        // list. The light/dark switch (1887C) uses the lists whether this is on or off.
        private bool _followWindowsMode;
        public bool FollowWindowsMode
        {
            get => _followWindowsMode;
            set => Set(ref _followWindowsMode, value);
        }

        // The lists' themes, saved like Theme (ThemeNames.ToSaved: old names for Dark and Light until Ianitor pins).
        // Null = never chosen (not written): Dark and Light (ThemeModes.WhenDark / WhenLight).
        private string _themeWhenDark;
        public string ThemeWhenDark
        {
            get => _themeWhenDark;
            set => Set(ref _themeWhenDark, value);
        }

        private string _themeWhenLight;
        public string ThemeWhenLight
        {
            get => _themeWhenLight;
            set => Set(ref _themeWhenLight, value);
        }

        #endregion

        #region See-through (1878B 1879B 1880A 1891B)

        // One "theme=Step" pair per theme whose step was changed (ThemeModes.StepFor); a theme not listed starts at its
        // own step (Glass Strong, the others Off). Null = never changed (not written). "Blur behind" is
        // EnableMenuBarBlur (Settings.cs), which keeps its name and value (1880A).
        private string _seeThroughSteps;
        public string SeeThroughSteps
        {
            get => _seeThroughSteps;
            set => Set(ref _seeThroughSteps, value);
        }

        #endregion
    }
}
