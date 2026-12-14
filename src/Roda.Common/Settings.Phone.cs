namespace Roda.Common
{
    // Roda addition (11 Dec 2026, Milestone A, 2740A-2746A): the Phone room. Desktop build only.
    public partial class Settings
    {
        #region Your phone in Roda (2740A-2746A)

        // The phone the Phone room uses: adb's serial for it, and its own name. A phone on Wi-Fi gets a new address each
        // time, so the name finds it again. Empty = no phone added yet.
        private string _phoneSerial = "";
        public string PhoneSerial
        {
            get => _phoneSerial;
            set => Set(ref _phoneSerial, value ?? "");
        }

        private string _phoneName = "";
        public string PhoneName
        {
            get => _phoneName;
            set => Set(ref _phoneName, value ?? "");
        }

        // 14 Dec 2026: the phone's last address on Wi-Fi ("192.168.1.23"), where Roda looks for it on the fixed port
        // once it has stopped announcing itself (asleep), also after Roda restarts. Empty = not known.
        private string _phoneHost = "";
        public string PhoneHost
        {
            get => _phoneHost;
            set => Set(ref _phoneHost, value ?? "");
        }

        // 2744A: the phones plugged in by cable that the person said "Not now" to, one adb serial per line (the newest
        // last, at most 20). Roda does not offer them again.
        private string _phoneDeclined = "";
        public string PhoneDeclined
        {
            get => _phoneDeclined;
            set => Set(ref _phoneDeclined, value ?? "");
        }

        // 2740A, 2664C: the phone's screen opens in a window of its own instead of docked in the Phone room ("Open in its
        // own window" on the right-click menu, remembered). Off = docked, the default.
        private bool _phoneOwnWindow;
        public bool PhoneOwnWindow
        {
            get => _phoneOwnWindow;
            set => Set(ref _phoneOwnWindow, value);
        }

        #endregion
    }
}
