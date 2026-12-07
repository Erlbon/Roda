namespace Roda.Common
{
    // Roda addition (7 Dec 2026, 2195A-2202A): virtual desktops. Desktop build only. String lists are string[]: Set()
    // compares by reference, so assign a new array to save a change.
    public partial class Settings
    {
        #region Virtual desktops (2195A-2202A)

        // The current desktop's icon and name on the menu bar's left side, with the desktop list (1824B, 2197B).
        private bool _enableDesktopMenu = true;
        public bool EnableDesktopMenu
        {
            get => _enableDesktopMenu;
            set => Set(ref _enableDesktopMenu, value);
        }

        // The app bar's "Show all desktops" at the bottom (1845B): off = only the programs on this desktop.
        private bool _appBarAllDesktops;
        public bool AppBarAllDesktops
        {
            get => _appBarAllDesktops;
            set => Set(ref _appBarAllDesktops, value);
        }

        // The keys (2198B): all off except the move pair. A key is the modifiers then the key; the "go to" and "move"
        // rows keep their modifiers only (the keys are 1 to 9, and Left / Right).
        private bool _enableDesktopListHotKey;
        public bool EnableDesktopListHotKey
        {
            get => _enableDesktopListHotKey;
            set => Set(ref _enableDesktopListHotKey, value);
        }

        private string[] _desktopListHotKey = { "Ctrl", "Alt", "D" };
        public string[] DesktopListHotKey
        {
            get => _desktopListHotKey;
            set => Set(ref _desktopListHotKey, value);
        }

        private bool _enableGoToDesktopHotKeys;
        public bool EnableGoToDesktopHotKeys
        {
            get => _enableGoToDesktopHotKeys;
            set => Set(ref _enableGoToDesktopHotKeys, value);
        }

        private string[] _goToDesktopHotKeyModifiers = { "Ctrl", "Alt" };
        public string[] GoToDesktopHotKeyModifiers
        {
            get => _goToDesktopHotKeyModifiers;
            set => Set(ref _goToDesktopHotKeyModifiers, value);
        }

        private bool _enableMoveWindowDesktopHotKeys = true;
        public bool EnableMoveWindowDesktopHotKeys
        {
            get => _enableMoveWindowDesktopHotKeys;
            set => Set(ref _enableMoveWindowDesktopHotKeys, value);
        }

        private string[] _moveWindowDesktopHotKeyModifiers = { "Win", "Ctrl", "Shift" };
        public string[] MoveWindowDesktopHotKeyModifiers
        {
            get => _moveWindowDesktopHotKeyModifiers;
            set => Set(ref _moveWindowDesktopHotKeyModifiers, value);
        }

        #endregion
    }
}
