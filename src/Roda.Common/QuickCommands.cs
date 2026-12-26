// Roda addition (11 Dec 2026, 1629B; the owner: "Screen brightness can also go here. And airplane mode"). Licensed under
// the Apache License 2.0, like the rest of this tree. The typed commands of the search fields that change a setting of
// the PC: "vol 40", "bri 60", "airplane on". Free of WPF and of Windows so they can be tested.

using System;
using System.Linq;

namespace Roda.Common
{
    /// <summary>What a switch command asks for (airplane mode, Wi-Fi, Bluetooth).</summary>
    public enum SwitchRequest { Toggle, On, Off }

    /// <summary>The radios the search fields can switch (1629B, 11 Dec 2026).</summary>
    public enum PcRadio { WiFi, Bluetooth }

    /// <summary>The system menu's commands, typed in a search field (913, 16 Dec 2026), and "my IP".</summary>
    public enum PcCommand { Lock, Sleep, Hibernate, SwitchUser, SignOut, Restart, ShutDown, MyIp, EmptyRecycleBin }

    public static class QuickCommands
    {
        /// <summary>The percent a level command asks for ("vol 40", "bri 60 %"), or null when the text is not one: one
        /// of <paramref name="words"/>, then a whole number from 0 to 100, with or without a space first and a "%"
        /// after. Whole words, so "volcano 2" stays a search.</summary>
        public static int? Level(string text, params string[] words)
        {
            string t = (text ?? "").Trim();
            if (t.EndsWith("%", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1).TrimEnd();
            string[] parts = t.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return null;
            if (!words.Contains(parts[0].ToLowerInvariant())) return null;
            if (parts[1].Length > 3) return null;
            foreach (char c in parts[1]) if (c < '0' || c > '9') return null;
            int percent = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            return percent <= 100 ? percent : (int?)null;
        }

        /// <summary>The screen brightness asked for: "bri 60", "brightness 60", "lys 60", "lysstyrke 60" (Norwegian).
        /// 0 is the darkest the screen allows, not off.</summary>
        public static int? Brightness(string text) => Level(text, "bri", "brightness", "lys", "lysstyrke");

        /// <summary>A Wi-Fi or Bluetooth command (the owner, 11 Dec 2026: "Add Wi-Fi and Bluetooth on/off too"), or null
        /// when the text is not one: "wifi on", "wi-fi off", "wlan on", "bluetooth off", "bt on" ("på" and "av" too).
        /// Always with on or off, so a bare "bluetooth" stays a search (for Windows' Bluetooth page, say).</summary>
        public static (PcRadio Radio, bool On)? Radio(string text)
        {
            string[] parts = (text ?? "").Trim().ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return null;
            bool on;
            if (parts[1] == "on" || parts[1] == "på") on = true;
            else if (parts[1] == "off" || parts[1] == "av") on = false;
            else return null;
            switch (parts[0])
            {
                case "wifi": case "wi-fi": case "wlan": return (PcRadio.WiFi, on);
                case "bluetooth": case "bt": return (PcRadio.Bluetooth, on);
                default: return null;
            }
        }

        /// <summary>A dark mode command (the owner, 11 Dec 2026: "Add dark mode on/off too"), as a switch for dark: "dark
        /// mode" alone switches it; "dark mode on", "dark on", "dark mode off", "dark off" turn it that way; "light mode"
        /// (with "on", or alone) means dark off, "light mode off" dark on. Norwegian: "mørk modus", "mørkt", "lys
        /// modus", with "på" and "av". A bare "dark" stays a search.</summary>
        public static SwitchRequest? DarkMode(string text)
        {
            string[] parts = (text ?? "").Trim().ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;

            SwitchRequest request = SwitchRequest.Toggle;
            string last = parts[parts.Length - 1];
            if (last == "on" || last == "på") request = SwitchRequest.On;
            else if (last == "off" || last == "av") request = SwitchRequest.Off;
            int n = request == SwitchRequest.Toggle ? parts.Length : parts.Length - 1;
            string name = string.Join(" ", parts.Take(n));

            switch (name)
            {
                case "dark mode": case "mørk modus":
                    return request;
                case "dark": case "mørk": case "mørkt":
                    return request == SwitchRequest.Toggle ? (SwitchRequest?)null : request;
                case "light mode": case "lys modus":
                    // light on = dark off, light off = dark on; "light mode" alone turns light on
                    return request == SwitchRequest.Off ? SwitchRequest.On : SwitchRequest.Off;
                default:
                    return null;
            }
        }

        /// <summary>An airplane mode command, or null when the text is not one. "airplane mode" or "flight mode" (or
        /// "aeroplane mode", or the Norwegian "flymodus") alone switches it; with "on" or "off" ("på", "av") after it,
        /// or after a bare "airplane", it turns it that way. A bare "airplane" stays a search.</summary>
        public static SwitchRequest? Airplane(string text)
        {
            string[] parts = (text ?? "").Trim().ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;

            SwitchRequest request = SwitchRequest.Toggle;
            string last = parts[parts.Length - 1];
            if (last == "on" || last == "på") request = SwitchRequest.On;
            else if (last == "off" || last == "av") request = SwitchRequest.Off;
            int n = request == SwitchRequest.Toggle ? parts.Length : parts.Length - 1;
            string name = string.Join(" ", parts.Take(n));

            switch (name)
            {
                case "airplane mode": case "aeroplane mode": case "flight mode": case "plane mode": case "flymodus":
                    return request;
                case "airplane": case "aeroplane": case "flight": case "fly":
                    return request == SwitchRequest.Toggle ? (SwitchRequest?)null : request;
                default:
                    return null;
            }
        }

        /// <summary>A system command (913, PowerToys Run's System plugin as the model), or null when the text is not
        /// one. The whole text must be the command, in English or Norwegian: "lock", "sleep", "hibernate", "switch user", "sign out",
        /// "restart", "shut down", "my ip", "empty recycle bin" ("lås", "hvilemodus", "dvalemodus", "bytt bruker", "logg av",
        /// "start på nytt", "slå av", "min ip", "tøm papirkurven"). So "lock screen settings" or "restart manager" stay searches.</summary>
        public static PcCommand? Pc(string text)
        {
            string t = string.Join(" ", (text ?? "").Trim().ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            switch (t)
            {
                case "lock": case "lock pc": case "lås": case "lås pc": case "lås skjermen":
                    return PcCommand.Lock;
                case "sleep": case "hvilemodus":
                    return PcCommand.Sleep;
                case "hibernate": case "dvalemodus":
                    return PcCommand.Hibernate;
                case "switch user": case "change user": case "bytt bruker":
                    return PcCommand.SwitchUser;
                case "sign out": case "sign off": case "log off": case "log out": case "logg av": case "logg ut":
                    return PcCommand.SignOut;
                case "restart": case "reboot": case "start på nytt":
                    return PcCommand.Restart;
                case "shut down": case "shutdown": case "power off": case "slå av":
                    return PcCommand.ShutDown;
                case "my ip": case "my ip address": case "min ip": case "min ip-adresse":
                    return PcCommand.MyIp;
                case "empty recycle bin": case "empty the recycle bin": case "empty trash": case "empty bin":
                case "tøm papirkurv": case "tøm papirkurven":
                    return PcCommand.EmptyRecycleBin;
                default:
                    return null;
            }
        }
    }
}
