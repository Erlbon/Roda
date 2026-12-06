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
    }
}
