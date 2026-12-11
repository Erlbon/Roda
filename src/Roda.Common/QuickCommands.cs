// Roda addition (11 Dec 2026, 1629B; Erlend: "Screen brightness can also go here. And airplane mode"). Licensed under
// the Apache License 2.0, like the rest of this tree. The typed commands of the search fields that change a setting of
// the PC: "vol 40", "bri 60", "airplane on". Free of WPF and of Windows so they can be tested.

using System;
using System.Linq;

namespace Roda.Common
{
    /// <summary>What an airplane mode command asks for.</summary>
    public enum AirplaneRequest { Toggle, On, Off }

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

        /// <summary>An airplane mode command, or null when the text is not one. "airplane mode" or "flight mode" (or
        /// "aeroplane mode", or the Norwegian "flymodus") alone switches it; with "on" or "off" ("på", "av") after it,
        /// or after a bare "airplane", it turns it that way. A bare "airplane" stays a search.</summary>
        public static AirplaneRequest? Airplane(string text)
        {
            string[] parts = (text ?? "").Trim().ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;

            AirplaneRequest request = AirplaneRequest.Toggle;
            string last = parts[parts.Length - 1];
            if (last == "on" || last == "på") request = AirplaneRequest.On;
            else if (last == "off" || last == "av") request = AirplaneRequest.Off;
            int n = request == AirplaneRequest.Toggle ? parts.Length : parts.Length - 1;
            string name = string.Join(" ", parts.Take(n));

            switch (name)
            {
                case "airplane mode": case "aeroplane mode": case "flight mode": case "plane mode": case "flymodus":
                    return request;
                case "airplane": case "aeroplane": case "flight": case "fly":
                    return request == AirplaneRequest.Toggle ? (AirplaneRequest?)null : request;
                default:
                    return null;
            }
        }
    }
}
