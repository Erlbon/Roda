using System;

namespace Roda.Common
{
    // Roda addition (10 Dec 2026, ROADMAP 3ad, 2650-2669): the program panel's rooms and the Android room. Desktop build
    // only. The apps and their data are not here: they live in Aesop Fenestra's prefix, C:\Roda\Android (2654B).
    public partial class Settings
    {
        #region Rooms and Android apps (2650-2669)

        // 2662A: the room the program panel showed last: "Linux", "Android" or "Phone" (an old "Programs" opens Linux).
        private string _appBarRoom = "Linux";
        public string AppBarRoom
        {
            get => _appBarRoom;
            set => Set(ref _appBarRoom, value ?? "Linux");
        }

        // 2657A: an aesopfenestra.exe picked with "Use one I have..."; empty = Roda's own in C:\Roda\AesopFenestra, then PATH.
        private string _aesopFenestraPath = "";
        public string AesopFenestraPath
        {
            get => _aesopFenestraPath;
            set => Set(ref _aesopFenestraPath, value ?? "");
        }

        // 2661B: each app's window size, as JSON text {"<package>": 0|1|2} (Phone, Large phone, Tablet). Assign new
        // text to save a change. Missing = Phone.
        private string _androidSizes = "";
        public string AndroidSizes
        {
            get => _androidSizes;
            set => Set(ref _androidSizes, value ?? "");
        }

        // 2664C, 4242A: where each app opens, as JSON text {"<package>": 1|2} (1 = docked in the panel, 2 = its own window).
        // Missing = by the app's size (a Tablet in its own window, the others docked). Assign new text to save a change.
        private string _androidPlaces = "";
        public string AndroidPlaces
        {
            get => _androidPlaces;
            set => Set(ref _androidPlaces, value ?? "");
        }

        // 2669A, 4233A: when F-Droid's list was last fetched; null = never, so the first fetch still has to be asked for.
        private DateTime? _androidListFetchedAt;
        public DateTime? AndroidListFetchedAt
        {
            get => _androidListFetchedAt;
            set => Set(ref _androidListFetchedAt, value);
        }

        // 4233A: the apps from F-Droid are looked up once a day and updated, as on the phone.
        private bool _androidUpdatesByItself = true;
        public bool AndroidUpdatesByItself
        {
            get => _androidUpdatesByItself;
            set => Set(ref _androidUpdatesByItself, value);
        }

        #endregion
    }
}
