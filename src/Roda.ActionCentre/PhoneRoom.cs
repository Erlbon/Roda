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

    /// <summary>What the Phone room does; Roda's implementation uses adb and scrcpy (Milestone A).</summary>
    public interface IPhoneRoom
    {
        PhoneRoomStage Stage { get; }

        /// <summary>The phone's own name ("Pixel 8"); null before a phone is added.</summary>
        string PhoneName { get; }

        /// <summary>A line under the name or the card ("Connected over Wi-Fi", why pairing failed); null for none.</summary>
        string Status { get; }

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

        /// <summary>Stops using this phone: Roda forgets it (the phone keeps its own pairing until it is removed there).</summary>
        void Forget();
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

        /// <summary>The Screen · Apps switch (2742A) shows while there is a phone to show.</summary>
        public static bool HasSwitch(PhoneRoomStage stage) => stage == PhoneRoomStage.Ready || stage == PhoneRoomStage.Away;

        /// <summary>Back, home and recent apps work only while the phone is here.</summary>
        public static bool ButtonsWork(PhoneRoomStage stage) => stage == PhoneRoomStage.Ready;

        /// <summary>2745A: the phone's picture is dimmed while it is away.</summary>
        public static double PictureOpacity(PhoneRoomStage stage) => stage == PhoneRoomStage.Away ? 0.45 : 1.0;

        /// <summary>The view to show: "Apps" only when remembered and there is a phone; else "Screen".</summary>
        public static string View(string remembered, PhoneRoomStage stage) =>
            remembered == AppsView && HasSwitch(stage) ? AppsView : Screen;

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
