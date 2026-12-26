// Roda addition (7 Dec 2026, 2041C, 2042B, 2043C, 2044A, 2051A). Licensed under the Apache License 2.0, like the rest
// of this tree.
// Windows 11's Settings as one table: its twelve categories in Windows' own order, each with its pages, and a third
// level where Windows has a link for a sub-page (System, Display, Night light). The links are Microsoft's list
// ("Launch the Windows Settings app", learn.microsoft.com, read 7 Dec 2026); links that page marks removed or
// deprecated for Windows 11 are left out. Names are as Windows 11 shows them in British English. Words are Roda's own
// extra words for the search line (2043C); the smart search box (1923B) is to read the same table.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common.WindowsSettings
{
    public static class WindowsSettingsPages
    {
        public const string ControlPanelId = "controlpanel";
        public const string WindowsToolsId = "windowstools";
        public const string WindowsUpdateId = "windowsupdate";

        /// <summary>A new install's pins (2047A: the owner, "keep control panel and windows update pinned on top to
        /// start with").</summary>
        public static readonly string[] DefaultPins = { ControlPanelId, WindowsUpdateId };

        private static IReadOnlyList<SettingsPage> _all;

        /// <summary>The menu's top level: the twelve categories, then Control Panel and Windows tools.</summary>
        public static IReadOnlyList<SettingsPage> All => _all ?? (_all = Build());

        /// <summary>Every line below the top level and the top level itself, depth first.</summary>
        public static IEnumerable<SettingsPage> Flatten(IEnumerable<SettingsPage> roots)
        {
            foreach (SettingsPage p in roots)
            {
                yield return p;
                foreach (SettingsPage c in Flatten(p.Children)) yield return c;
            }
        }

        public static SettingsPage Find(string id) =>
            Flatten(All).FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>Puts the lines read from this Windows (Control Panel's applets, the tools) under their submenu,
        /// A to Z, so the menu and the search line both have them.</summary>
        public static void Fill(SettingsPage parent, IEnumerable<SettingsPage> lines)
        {
            parent.Children.Clear();
            Adopt(parent, lines.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToArray());
        }

        // ---- the table ----

        private static SettingsPage Cat(string id, string name, string glyph, string link, string words, params SettingsPage[] pages)
        {
            var c = new SettingsPage
            {
                Id = id, Name = name, Glyph = glyph, Target = link,
                Kind = link == null ? SettingsPageKind.Group : SettingsPageKind.WindowsSettings,
                Words = SplitWords(words),
            };
            Adopt(c, pages);
            return c;
        }

        private static SettingsPage P(string link, string name, string words = "", PcPart needs = PcPart.None, params SettingsPage[] subPages)
        {
            var p = new SettingsPage
            {
                Id = link, Name = name, Target = "ms-settings:" + link, Needs = needs, Words = SplitWords(words),
            };
            Adopt(p, subPages);
            return p;
        }

        /// <summary>A group of pages with no page of its own.</summary>
        private static SettingsPage G(string id, string name, string words, params SettingsPage[] pages)
        {
            var g = new SettingsPage { Id = id, Name = name, Kind = SettingsPageKind.Group, Words = SplitWords(words) };
            Adopt(g, pages);
            return g;
        }

        private static void Adopt(SettingsPage parent, SettingsPage[] children)
        {
            foreach (SettingsPage c in children)
            {
                c.Parent = parent;
                parent.Children.Add(c);
            }
        }

        private static string[] SplitWords(string words) =>
            (words ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Replace('_', ' ').ToLowerInvariant()).ToArray();

        // Glyphs (Segoe Fluent Icons, falling back to Segoe MDL2 Assets): the icons Windows' Settings draws in its own
        // left column where the font has them.
        private static List<SettingsPage> Build()
        {
            var list = new List<SettingsPage>
            {
                Cat("home", "Home", "", "ms-settings:home", "start overview recommended"),

                Cat("system", "System", "", null, "pc computer",
                    P("display", "Display", "screen monitor resolution scale brightness orientation refresh_rate multiple_displays",
                        PcPart.None,
                        P("nightlight", "Night light", "blue_light warm evening night_mode"),
                        P("display-hdr", "HDR", "high_dynamic_range video"),
                        P("display-advancedgraphics", "Graphics", "gpu graphics_card per-app"),
                        P("display-advancedgraphics-default", "Default graphics settings", "gpu hardware-accelerated scheduling")),
                    P("sound", "Sound", "audio volume speakers headphones output input microphone", PcPart.None,
                        P("sound-devices", "All sound devices", "audio speakers headphones"),
                        P("apps-volume", "Volume mixer", "audio per-app loudness"),
                        P("sound-defaultoutputproperties", "Default output device", "speakers headphones"),
                        P("sound-defaultinputproperties", "Default input device", "microphone mic")),
                    P("notifications", "Notifications", "alerts toasts banners do_not_disturb"),
                    P("quiethours", "Focus", "focus_assist do_not_disturb quiet"),
                    P("powersleep", "Power & battery", "sleep screen_off power_mode energy", PcPart.None,
                        P("batterysaver", "Battery saver", "energy_saver", PcPart.Battery),
                        P("batterysaver-usagedetails", "Battery usage", "battery_use", PcPart.Battery),
                        P("energyrecommendations", "Energy recommendations", "power_saving")),
                    P("storagesense", "Storage", "disk space drive free_space", PcPart.None,
                        P("storagepolicies", "Storage Sense", "clean_up temporary_files recycle_bin"),
                        P("storagerecommendations", "Cleanup recommendations", "clean_up free_space"),
                        P("disksandvolumes", "Disks & volumes", "partition format drive_letter"),
                        P("savelocations", "Where new content is saved", "save_locations default_folder")),
                    P("crossdevice", "Nearby sharing", "share shared_experiences"),
                    P("multitasking", "Multitasking", "snap windows alt+tab virtual_desktops"),
                    P("developers", "For developers", "developer_mode sudo"),
                    P("activation", "Activation", "product_key licence license"),
                    P("troubleshoot", "Troubleshoot", "fix problems repair"),
                    P("recovery", "Recovery", "reset reinstall go_back advanced_startup"),
                    P("project", "Projecting to this PC", "miracast wireless_display"),
                    P("remotedesktop", "Remote Desktop", "rdp remote_access"),
                    P("clipboard", "Clipboard", "copy paste history"),
                    P("about", "About", "pc_name rename specifications device_specs windows_version ram")),

                Cat("devices", "Bluetooth & devices", "", null, "peripherals hardware",
                    P("connecteddevices", "Devices", "add_device peripherals"),
                    P("bluetooth", "Bluetooth", "pair wireless headphones", PcPart.Bluetooth),
                    P("printers", "Printers & scanners", "print printer scanner"),
                    P("mobile-devices", "Mobile devices", "phone phone_link android iphone"),
                    P("camera", "Cameras", "webcam camera"),
                    P("mousetouchpad", "Mouse", "pointer scroll wheel buttons"),
                    P("devices-touchpad", "Touchpad", "trackpad gestures tap", PcPart.Touchpad),
                    P("devices-touch", "Touch", "touch_screen gestures", PcPart.Touch),
                    P("pen", "Pen & Windows Ink", "stylus ink", PcPart.Pen,
                        P("pen-button", "Pen shortcut button", "stylus button", PcPart.Pen)),
                    P("autoplay", "AutoPlay", "usb_stick removable"),
                    P("usb", "USB", "usb_notifications")),

                Cat("network", "Network & internet", "", "ms-settings:network-status", "internet connection online",
                    P("network-wifi", "Wi-Fi", "wifi wireless wlan hotspot", PcPart.WiFi,
                        P("network-wifisettings", "Manage known networks", "saved_networks forget", PcPart.WiFi)),
                    P("network-ethernet", "Ethernet", "cable wired lan ip"),
                    P("network-vpn", "VPN", "virtual_private_network"),
                    P("network-mobilehotspot", "Mobile hotspot", "share_connection tethering"),
                    P("network-cellular", "Mobile network", "cellular sim lte 5g", PcPart.Cellular),
                    P("network-airplanemode", "Aeroplane mode", "airplane_mode flight_mode radios"),
                    P("network-proxy", "Proxy", "proxy_server pac"),
                    P("network-dialup", "Dial-up", "modem"),
                    P("network-advancedsettings", "Advanced network settings", "adapters dns ip network_reset sharing")),

                Cat("personalisation", "Personalisation", "", "ms-settings:personalization", "personalization look appearance",
                    P("personalization-background", "Background", "wallpaper desktop_picture slideshow"),
                    P("colors", "Colours", "colors dark_mode light_mode accent_colour accent_color transparency"),
                    P("themes", "Themes", "theme sounds cursor desktop_icons"),
                    P("personalization-lighting", "Dynamic Lighting", "rgb led"),
                    P("lockscreen", "Lock screen", "screen_saver lock_screen_picture spotlight"),
                    P("personalization-textinput", "Text input", "touch_keyboard emoji ime", PcPart.None,
                        P("personalization-touchkeyboard", "Touch keyboard", "on-screen_keyboard")),
                    P("personalization-start", "Start", "start_menu recommended", PcPart.None,
                        P("personalization-start-places", "Folders", "folders_on_start")),
                    P("taskbar", "Taskbar", "taskbar_alignment system_tray"),
                    P("fonts", "Fonts", "typeface install_font"),
                    P("deviceusage", "Device usage", "customise customize tips")),

                Cat("apps", "Apps", "", null, "programs applications software",
                    P("appsfeatures", "Installed apps", "uninstall remove programs_and_features"),
                    P("defaultapps", "Default apps", "default_browser open_with file_associations"),
                    P("maps", "Offline maps", "map", PcPart.None,
                        P("maps-downloadmaps", "Download maps", "map")),
                    P("optionalfeatures", "Optional features", "features add_feature"),
                    P("appsforwebsites", "Apps for websites", "links"),
                    P("videoplayback", "Video playback", "hdr_video"),
                    P("startupapps", "Startup", "startup_apps autostart run_at_login")),

                Cat("accounts", "Accounts", "", null, "user users profile",
                    P("yourinfo", "Your info", "account picture microsoft_account"),
                    P("emailandaccounts", "Email & accounts", "mail"),
                    P("signinoptions", "Sign-in options", "password pin windows_hello fingerprint face dynamic_lock"),
                    P("family-group", "Family", "parental children"),
                    P("sync", "Windows backup", "backup sync onedrive"),
                    P("otherusers", "Other users", "add_user local_account guest"),
                    P("workplace", "Access work or school", "work school domain azure mdm")),

                Cat("time", "Time & language", "", null, "clock locale",
                    P("dateandtime", "Date & time", "clock time_zone sync_time"),
                    P("regionlanguage", "Language & region", "language display_language country region_format", PcPart.None,
                        P("regionformatting", "Regional format", "date_format number_format"),
                        P("keyboard-advanced", "Advanced keyboard settings", "input_method language_bar")),
                    P("typing", "Typing", "spelling autocorrect text_suggestions"),
                    P("speech", "Speech", "voice speech_recognition")),

                Cat("gaming", "Gaming", "", null, "games xbox",
                    P("gaming-gamebar", "Game Bar", "xbox_game_bar controller"),
                    P("gaming-gamedvr", "Captures", "game_dvr record clips screenshots"),
                    P("gaming-gamemode", "Game Mode", "performance")),

                Cat("accessibility", "Accessibility", "", null, "ease_of_access a11y",
                    P("easeofaccess-display", "Text size", "font_size bigger_text larger_text"),
                    P("easeofaccess-visualeffects", "Visual effects", "animations scroll_bars transparency"),
                    P("easeofaccess-mousepointer", "Mouse pointer and touch", "cursor pointer_size pointer_colour"),
                    P("easeofaccess-cursor", "Text cursor", "caret cursor_thickness"),
                    P("easeofaccess-magnifier", "Magnifier", "zoom enlarge"),
                    P("easeofaccess-colorfilter", "Colour filters", "color_filters colour_blind grayscale greyscale"),
                    P("easeofaccess-highcontrast", "Contrast themes", "high_contrast"),
                    P("easeofaccess-narrator", "Narrator", "screen_reader read_aloud"),
                    P("easeofaccess-audio", "Audio", "mono_audio flash_screen"),
                    P("easeofaccess-closedcaptioning", "Captions", "subtitles closed_captions live_captions"),
                    P("easeofaccess-hearingaids", "Hearing devices", "hearing_aids"),
                    P("easeofaccess-speechrecognition", "Speech", "voice_access dictation"),
                    P("easeofaccess-keyboard", "Keyboard", "sticky_keys filter_keys on-screen_keyboard"),
                    P("easeofaccess-mouse", "Mouse", "mouse_keys numeric_keypad"),
                    P("easeofaccess-eyecontrol", "Eye control", "eye_tracker")),

                Cat("privacy", "Privacy & security", "", "ms-settings:privacy", "privacy security permissions",
                    P("windowsdefender", "Windows Security", "antivirus defender firewall virus"),
                    P("findmydevice", "Find my device", "lost stolen location"),
                    P("deviceencryption", "Device encryption", "bitlocker encrypt"),
                    P("privacy-general", "General", "advertising_id tracking"),
                    P("privacy-speech", "Speech", "online_speech_recognition"),
                    P("privacy-speechtyping", "Inking & typing personalisation", "dictionary"),
                    P("privacy-feedback", "Diagnostics & feedback", "telemetry diagnostic_data"),
                    P("privacy-activityhistory", "Activity history", "timeline"),
                    P("search-permissions", "Search permissions", "safesearch cloud_search"),
                    P("search-moredetails", "Searching Windows", "indexing index"),
                    G("apppermissions", "App permissions", "permissions access",
                        P("privacy-location", "Location", "gps where"),
                        P("privacy-webcam", "Camera", "webcam"),
                        P("privacy-microphone", "Microphone", "mic"),
                        P("privacy-voiceactivation", "Voice activation", "voice assistant"),
                        P("privacy-notifications", "Notifications", "notification_access"),
                        P("privacy-accountinfo", "Account info", "name picture"),
                        P("privacy-contacts", "Contacts", "people"),
                        P("privacy-calendar", "Calendar", "appointments"),
                        P("privacy-phonecalls", "Phone calls", "calls"),
                        P("privacy-callhistory", "Call history", "calls"),
                        P("privacy-email", "Email", "mail"),
                        P("privacy-tasks", "Tasks", "to-do"),
                        P("privacy-messaging", "Messaging", "sms text_messages"),
                        P("privacy-radios", "Radios", "bluetooth_radio"),
                        P("privacy-customdevices", "Other devices", "devices"),
                        P("privacy-appdiagnostics", "App diagnostics", "diagnostics"),
                        P("privacy-automaticfiledownloads", "Automatic file downloads", "downloads"),
                        P("privacy-documents", "Documents", "files"),
                        P("privacy-downloadsfolder", "Downloads folder", "downloads"),
                        P("privacy-musiclibrary", "Music library", "music"),
                        P("privacy-pictures", "Pictures", "photos"),
                        P("privacy-videos", "Videos", "video"),
                        P("privacy-broadfilesystemaccess", "File system", "files_access"),
                        P("privacy-graphicscaptureprogrammatic", "Screenshots and apps", "screen_capture"),
                        P("privacy-graphicscapturewithoutborder", "Screenshot borders", "screen_capture border"))),

                Cat(WindowsUpdateId, "Windows Update", "", "ms-settings:windowsupdate", "update updates patches check_for_updates",
                    P("windowsupdate-history", "Update history", "installed_updates uninstall_updates"),
                    P("windowsupdate-options", "Advanced options", "metered pause", PcPart.None,
                        P("windowsupdate-optionalupdates", "Optional updates", "drivers"),
                        P("windowsupdate-activehours", "Active hours", "restart_hours"),
                        P("windowsupdate-restartoptions", "Restart options", "restart reboot"),
                        P("delivery-optimization", "Delivery Optimisation", "delivery_optimization peer bandwidth")),
                    P("windowsinsider-optin", "Windows Insider Programme", "insider preview beta dev_channel")),

                new SettingsPage { Id = ControlPanelId, Name = "Control Panel", Target = "control.exe", Kind = SettingsPageKind.ControlPanel,
                    Words = SplitWords("control_panel applets classic") },
                new SettingsPage { Id = WindowsToolsId, Name = "Windows tools", Kind = SettingsPageKind.WindowsTools,
                    Target = "shell:::{D20EA4E1-3957-11d2-A40B-0C5020524153}",
                    Words = SplitWords("administrative_tools admin_tools windows_tools mmc") },
            };
            return list;
        }
    }
}
