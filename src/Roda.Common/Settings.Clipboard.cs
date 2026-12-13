// Roda addition (13 Dec 2026, ROADMAP 1643A, 2920A-2927A): clipboard history settings (desktop build only).
namespace Roda.Common
{
    public partial class Settings
    {
        private bool _enableClipboardHistory = true;
        public bool EnableClipboardHistory
        {
            get => _enableClipboardHistory;
            set => Set(ref _enableClipboardHistory, value);
        }

        private bool _enableClipboardHotKey = true;
        public bool EnableClipboardHotKey
        {
            get => _enableClipboardHotKey;
            set => Set(ref _enableClipboardHotKey, value);
        }

        // 2921A: Win+V by default; if Windows or Explorer holds it, HotKeyStatus marks it taken in Settings.
        private string[] _clipboardHotKey = { "Win", "None", "V" };
        public string[] ClipboardHotKey
        {
            get => _clipboardHotKey;
            set => Set(ref _clipboardHotKey, value);
        }

        // 2925A: 200 items / 30 days in active history.csv; pinned items never expire.
        private int _clipboardMaxItems = 200;
        public int ClipboardMaxItems
        {
            get => _clipboardMaxItems;
            set => Set(ref _clipboardMaxItems, value < 10 ? 10 : (value > 5000 ? 5000 : value));
        }

        private int _clipboardRetentionDays = 30;
        public int ClipboardRetentionDays
        {
            get => _clipboardRetentionDays;
            set => Set(ref _clipboardRetentionDays, value < 0 ? 0 : (value > 3650 ? 3650 : value));
        }

        // 2926A: honour Windows privacy flags and skip common password managers by default.
        private bool _clipboardHonorPrivacyFlags = true;
        public bool ClipboardHonorPrivacyFlags
        {
            get => _clipboardHonorPrivacyFlags;
            set => Set(ref _clipboardHonorPrivacyFlags, value);
        }

        private string _clipboardExcludedApps = "KeePass, KeePassXC, Bitwarden, 1Password";
        public string ClipboardExcludedApps
        {
            get => _clipboardExcludedApps;
            set => Set(ref _clipboardExcludedApps, value ?? "");
        }

        // 2920A: open at the pointer by default when triggered by shortcut (false = screen centre).
        private bool _clipboardPopupAtPointer = true;
        public bool ClipboardPopupAtPointer
        {
            get => _clipboardPopupAtPointer;
            set => Set(ref _clipboardPopupAtPointer, value);
        }
    }
}
