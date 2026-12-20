// Roda addition (11 Dec 2026, Milestone A, 2740A-2746A). Licensed under the Apache License 2.0.
// The Phone room (2740A): your phone in the program panel, next to Programs and Android. The panel only draws it; the
// work (adb, scrcpy, pairing) is done by an IPhoneRoom that Roda registers in PhoneRooms.Current, as the Android room
// does, so this library needs no reference to the engine's code.
using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>Where the Phone room is.</summary>
    public enum PhoneRoomStage
    {
        /// <summary>The part that shows a phone (scrcpy, with adb) is not added yet: the room offers it.</summary>
        NoTools,

        /// <summary>No phone added yet: the room offers to add one (2743A, a QR code).</summary>
        NoPhone,

        /// <summary>The QR code is shown and Roda waits for the phone to scan it.</summary>
        Pairing,

        /// <summary>A phone is plugged in, but USB debugging has not been allowed on it yet.</summary>
        Unauthorized,

        /// <summary>The phone is here and can be used.</summary>
        Ready,

        /// <summary>The phone was here and is gone (2745A): its picture stays, dimmed, and Roda reconnects by itself.</summary>
        Away,
    }

    /// <summary>Android's three buttons under the phone's screen (2741A).</summary>
    public enum PhoneButton { Back, Home, Recent }

    /// <summary>One plain-English limitation shown in the Backup view (3876A).</summary>
    public sealed class PhoneBackupLimitView
    {
        public string Title { get; init; }
        public string Detail { get; init; }
    }

    /// <summary>Snapshot of the Phone room's Backup view state (3870A-3876A; keeps Roda.ActionCentre free of Roda.Machines).</summary>
    public sealed class PhoneBackupViewState
    {
        public bool Running { get; init; }
        public bool Verifying { get; init; }
        public string Phase { get; init; }
        public string CurrentFile { get; init; }
        public int CompletedFiles { get; init; }
        public int TotalFiles { get; init; }
        public double ProgressFraction { get; init; }
        public bool HasBackup { get; init; }
        public bool LastComplete { get; init; }
        public DateTime? LastBackupUtc { get; init; }
        public int LastSavedFiles { get; init; }
        public int LastSkippedFiles { get; init; }
        public string LastSavedSizeText { get; init; }
        public string BackupFolder { get; init; }
        public string LatestSummaryPath { get; init; }
        public string VerifyMessage { get; init; }
        public bool? VerifyOk { get; init; }
        public int SelectedCategories { get; init; }
        public bool LimitsExpanded { get; init; }
        public bool FilesOnlyMode { get; init; }
        public string MtpPhoneName { get; init; }
        public bool CanStartBackup { get; init; }
        public IReadOnlyList<PhoneBackupLimitView> Limits { get; init; } = Array.Empty<PhoneBackupLimitView>();
    }

    /// <summary>What the Phone room does; Roda's implementation uses adb and scrcpy (Milestone A).</summary>
    public interface IPhoneRoom
    {
        PhoneRoomStage Stage { get; }

        /// <summary>The phone's own name ("Pixel 8"); null before a phone is added.</summary>
        string PhoneName { get; }

        /// <summary>A line under the name or the card ("Connected over Wi-Fi", why pairing failed); null for none.</summary>
        string Status { get; }

        /// <summary>True while the phone here is connected over Wi-Fi; false over a USB cable, or with no phone here.</summary>
        bool Wireless { get; }

        /// <summary>The QR code to scan while pairing: dark (true) and light modules, with its light border; else null.</summary>
        bool[,] PairingCode { get; }

        /// <summary>The phone's apps, as Android's app drawer lists them (2742A); empty until read.</summary>
        IReadOnlyList<AndroidTile> Apps { get; }

        /// <summary>True while the apps are being read.</summary>
        bool ReadingApps { get; }

        /// <summary>The stage, the phone or the apps changed (from any thread).</summary>
        event EventHandler Changed;

        /// <summary>Looks for the phone again (in the background; Changed follows).</summary>
        void Refresh();

        /// <summary>The room is on screen (true) or not: Roda looks for the phone more often while it is.</summary>
        void Watching(bool shown);

        /// <summary>Opens the Spokes page on the part the room needs; nothing is downloaded without a yes there.</summary>
        void GetTools();

        /// <summary>3662C: true when PhoneBox, the info screen's part, is on this PC (or not on Roda's list).</summary>
        bool InfoScreenThere { get; }

        /// <summary>3662C: "Use an old phone as an info screen": the same Add as the Spokes page's row.</summary>
        void GetInfoScreen();

        /// <summary>3668C: "Put the PhoneBox app on the phone": the agent installs it over USB; says what happened or what to do.</summary>
        void PutInfoScreenApp();

        /// <summary>"Add your phone...": makes a pairing code and waits for the phone to scan it (2743A).</summary>
        void StartPairing();

        void CancelPairing();

        /// <summary>The whole phone, in a window of its own.</summary>
        void ShowScreen();

        /// <summary>One app in a window of its own (2742A).</summary>
        void OpenApp(AndroidTile app);

        /// <summary>Back, home or recent apps (2741A).</summary>
        void Press(PhoneButton button);

        /// <summary>Reads the apps again.</summary>
        void RefreshApps();

        /// <summary>The Apps view is on screen: reads the icons that are missing, in the background (Changed follows
        /// as they come). Does nothing when they are read, or being read.</summary>
        void WantIcons();

        /// <summary>Stops using this phone: Roda forgets it (the phone keeps its own pairing until it is removed there).</summary>
        void Forget();

        // ---- The screen docked in the room (2740A, 2664C) ----

        /// <summary>The phone's screen, height over width (2400 / 1080 for most phones); used to fit the docked screen.</summary>
        double ScreenAspect { get; }

        /// <summary>True when the screen opens in a window of its own instead of docked ("Open in its own window").</summary>
        bool OwnWindow { get; }

        /// <summary>Remembers where the screen opens; going to its own window closes the docked one, and back.</summary>
        void SetOwnWindow(bool own);

        /// <summary>The docked screen's window (scrcpy's, borderless, kept out of the window bar) once it runs; else zero.
        /// The panel places it over the room and hides it.</summary>
        IntPtr DockedWindow { get; }

        /// <summary>Starts the docked screen at this place on screen (device pixels), when it does not run yet.</summary>
        void Dock(int x, int y, int width, int height);

        /// <summary>Stops the docked screen (the panel has been closed a while, or the room left).</summary>
        void Undock();

        // ---- User phone backups (3870A-3877A) ----

        /// <summary>Current Backup view state (never null when implemented).</summary>
        PhoneBackupViewState Backup { get; }

        /// <summary>True once when a status-panel plug-in offer asked to open straight onto the Backup view (3871A).</summary>
        bool ConsumeOpenBackupView();

        void StartBackup();
        void CancelBackup();
        void VerifyBackup();
        void OpenBackupFolder();
        void OpenBackupSummary();
        void ChooseBackupFolder();
        void ToggleBackupCategory(int categoryFlag);
        void ToggleBackupLimits();
    }

    /// <summary>Where Roda registers its Phone room. Null = no Phone room (RodaPE, or not set up by Roda).</summary>
    public static class PhoneRooms
    {
        private static IPhoneRoom _current;

        public static IPhoneRoom Current
        {
            get => _current;
            set { _current = value; CurrentChanged?.Invoke(null, EventArgs.Empty); }
        }

        public static event EventHandler CurrentChanged;
    }

    /// <summary>The Phone room's drawing rules. Pure (the tests use them).</summary>
    public static class PhoneRoomRules
    {
        public const string Screen = "Screen";
        public const string AppsView = "Apps";
        public const string BackupView = "Backup";

        /// <summary>The Screen · Apps · Backup switch (2742A, 3870A) shows while there is a phone to show.</summary>
        public static bool HasSwitch(PhoneRoomStage stage) => stage == PhoneRoomStage.Ready || stage == PhoneRoomStage.Away;

        /// <summary>Back, home and recent apps work only while the phone is here.</summary>
        public static bool ButtonsWork(PhoneRoomStage stage) => stage == PhoneRoomStage.Ready;

        /// <summary>2745A: the phone's picture is dimmed while it is away.</summary>
        public static double PictureOpacity(PhoneRoomStage stage) => stage == PhoneRoomStage.Away ? 0.45 : 1.0;

        /// <summary>The view to show: "Apps" or "Backup" when remembered and there is a phone; else "Screen".</summary>
        public static string View(string remembered, PhoneRoomStage stage) =>
            HasSwitch(stage) && (remembered == AppsView || remembered == BackupView) ? remembered : Screen;

        /// <summary>The wide panel of the Phone room's Apps and Backup views (440 DIP, 2742A / 3870A).</summary>
        public const double WideDip = 440;

        /// <summary>What the panel holds beside the docked screen, in DIP: the room's margins (12 + 12), the panel's edge
        /// line (1) and the spot's line (2 + 2).</summary>
        public const double DockChromeDip = 29;

        /// <summary>The screen is docked in the room (2740A, 2664C): the Phone room on its Screen view, the phone here, and
        /// not sent to a window of its own.</summary>
        public static bool Docks(string room, PhoneRoomStage stage, string view, bool ownWindow) =>
            room == PanelRooms.Phone && stage == PhoneRoomStage.Ready && view == Screen && !ownWindow;

        /// <summary>
        /// The panel's width in DIP for what it shows: <paramref name="docked"/> while the phone's screen is docked
        /// (DockedWidth); wide (440 DIP) for the Phone room's Apps and Backup views (3870A); else <paramref name="narrow"/>.
        /// </summary>
        public static double PanelWidth(string room, PhoneRoomStage stage, string view, bool ownWindow, double narrow, double docked)
        {
            if (room != PanelRooms.Phone) return narrow;
            if (Docks(room, stage, view, ownWindow)) return docked;
            string active = View(view, stage);
            return HasSwitch(stage) && (active == AppsView || active == BackupView) ? WideDip : narrow;
        }

        /// <summary>
        /// 3871A: whether to post a calm one-time status-panel backup offer when a known phone is plugged in by USB:
        /// once per plug-in, only when there is no completed backup yet or the newest one is older than 7 days.
        /// </summary>
        public static bool ShouldOfferBackup(bool hasCompletedBackup, DateTime? lastCompletedUtc, DateTime nowUtc, bool alreadyOfferedThisPlugIn)
        {
            if (alreadyOfferedThisPlugIn) return false;
            if (!hasCompletedBackup || lastCompletedUtc == null) return true;
            return (nowUtc - lastCompletedUtc.Value) > TimeSpan.FromDays(7);
        }

        /// <summary>
        /// The panel's width while the screen is docked (14 Dec 2026, Erlend: "I asked for the phone screen to be
        /// widened"): just wide enough for the screen as tall as its spot, at the phone's shape, so the height
        /// decides and no black bars are left at the sides. Never narrower than <paramref name="narrow"/>, nor wider
        /// than <paramref name="max"/> (a tablet's wide screen would take the desktop).
        /// </summary>
        public static double DockedWidth(double spotHeightDip, double aspect, double narrow, double max)
        {
            double width = Math.Ceiling((spotHeightDip - 4) / Shape(aspect) + DockChromeDip);
            return Math.Max(narrow, Math.Min(max, width));
        }

        /// <summary>The phone's shape, height over width; a usual phone's (20:9) until it is known.</summary>
        private static double Shape(double aspect) => aspect > 0 && !double.IsNaN(aspect) ? aspect : 20.0 / 9.0;

        /// <summary>
        /// Where the docked screen goes inside its spot: as large as fits with the phone's shape (height over width),
        /// centred. All in the same units (device pixels). A spot too small gives an empty size.
        /// </summary>
        public static (int X, int Y, int Width, int Height) Fit(int x, int y, int width, int height, double aspect)
        {
            if (width <= 0 || height <= 0) return (x, y, 0, 0);
            aspect = Shape(aspect);
            int w = width, h = (int)Math.Round(width * aspect);
            if (h > height) { h = height; w = (int)Math.Round(height / aspect); }
            return (x + (width - w) / 2, y + (height - h) / 2, w, h);
        }

        /// <summary>How long the docked screen keeps running after the panel closes, so opening it again is quick; then
        /// it stops, and its video no longer costs anything (the idle budget, ROADMAP 3af).</summary>
        public static readonly TimeSpan DockGrace = TimeSpan.FromSeconds(30);

        /// <summary>How often Roda looks for the phone: often while the room is on screen, now and then while a phone is
        /// in use or away (2745A), never otherwise (the idle budget, ROADMAP 3af). Null = do not look.</summary>
        public static TimeSpan? LookEvery(PhoneRoomStage stage, bool shown)
        {
            if (shown && stage != PhoneRoomStage.NoTools && stage != PhoneRoomStage.Pairing) return TimeSpan.FromSeconds(5);
            if (stage == PhoneRoomStage.Ready || stage == PhoneRoomStage.Away || stage == PhoneRoomStage.Unauthorized) return TimeSpan.FromSeconds(30);
            return null;
        }
    }
}
