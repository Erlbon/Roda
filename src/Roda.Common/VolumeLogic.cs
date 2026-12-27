// Roda addition (11 Dec 2026, cards 887 and 888, answers 2700A to 2706A). Licensed under the Apache License 2.0, like the
// rest of this tree. The rules behind the volume popup, free of WPF and of Windows so they can be tested: the wheel's
// steps (2702B), how many bars of the stepped edge are lit (2707), the order and names of the programs (2704B), and
// the PnP device interface id Windows' per-program audio policy expects (DEVINTERFACE_AUDIO_RENDER / CAPTURE).

using System;

namespace Roda.Common
{
    /// <summary>Collects mouse-wheel movement into whole notches. A wheel notch is 120; a touchpad sends small amounts,
    /// which are added up so a gentle scroll moves the volume gently (2702B).</summary>
    public sealed class WheelSteps
    {
        private double _sum;

        /// <summary>Adds one wheel event; returns the whole notches now due (negative = down), keeping the rest.</summary>
        public int Add(int delta)
        {
            _sum += delta;
            int notches = (int)(_sum / 120);
            _sum -= notches * 120;
            return notches;
        }

        public void Reset() => _sum = 0;
    }

    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B): the default speaker's volume for the search fields, filled in by the menu bar
    /// (which has the Windows audio code); null where there is none (RodaPE). Set: 0 mutes, anything else sets the level
    /// and unmutes. Current: the level in percent and whether it is muted, or null when no speaker answers.
    /// </summary>
    public static class SpeakerVolume
    {
        public static Action<int> Set;
        public static Func<(int Percent, bool Muted)?> Current;
        public static bool Available => Set != null;

        /// <summary>The deck's balance knob (4348B): -1 all left, 1 all right; null when the speaker has one channel.</summary>
        public static Func<float?> Balance;
        public static Action<float> SetBalance;

        /// <summary>The deck's two meters (4346A): how loud each side is playing now, 0 to 1.</summary>
        public static Func<(float Left, float Right)> Levels;
    }

    public static class VolumeLogic
    {
        /// <summary>The number of bars in the stepped edge with a needle (2707A).</summary>
        public const int Bars = 12;

        /// <summary>Percent per wheel notch (2702B): 2, and 1 while Shift is held.</summary>
        public static int StepPercent(bool shift) => shift ? 1 : 2;

        /// <summary>The level in whole percent, 0 to 100.</summary>
        public static int Percent(float level) => Clamp((int)Math.Round(level * 100.0));

        public static int Clamp(int percent) => Math.Max(0, Math.Min(100, percent));

        /// <summary>Where the balance stands for these two channel levels; 0 when both are silent.</summary>
        public static float BalanceOf(float left, float right)
        {
            float top = Math.Max(left, right);
            return top <= 0 ? 0 : (right - left) / top;
        }

        /// <summary>The two channel levels for a balance: the louder side keeps <paramref name="top"/>.</summary>
        public static (float Left, float Right) Channels(float top, float balance)
        {
            balance = Math.Clamp(balance, -1f, 1f);
            return (top * (balance > 0 ? 1 - balance : 1), top * (balance < 0 ? 1 + balance : 1));
        }

        /// <summary>The new level (0 to 1) after <paramref name="notches"/> wheel notches.</summary>
        public static float Wheel(float level, int notches, bool shift)
        {
            int p = Clamp(Percent(level) + notches * StepPercent(shift));
            return p / 100f;
        }

        /// <summary>The new level after a key: Up and Down 2 %, Page keys 10 %, Home and End to 0 and 100.</summary>
        public static int Key(int percent, string key)
        {
            switch (key)
            {
                case "Up": case "Right": return Clamp(percent + 2);
                case "Down": case "Left": return Clamp(percent - 2);
                case "PageUp": return Clamp(percent + 10);
                case "PageDown": return Clamp(percent - 10);
                case "Home": return 0;
                case "End": return 100;
                default: return percent;
            }
        }

        /// <summary>How many of the <see cref="Bars"/> bars are lit: none at 0 %, at least one above it.</summary>
        public static int LitBars(int percent)
        {
            if (percent <= 0) return 0;
            return Math.Max(1, Math.Min(Bars, (int)Math.Round(percent / 100.0 * Bars)));
        }

        /// <summary>The height of bar <paramref name="index"/> (0 first) between the cut and the full height.</summary>
        public static double BarHeight(int index, double cut, double full) => cut + (full - cut) * (index + 1) / Bars;

        /// <summary>The percent for a click or drag at <paramref name="fraction"/> (0 to 1) of the control's width.</summary>
        public static int PercentAt(double fraction) => Clamp((int)Math.Round(fraction * 100.0));

        /// <summary>Which icon state shows: muted wins, then zero, then below half (2594A, the same as the menu bar's).</summary>
        public static VolumeState State(bool muted, int percent) => StatusIcons.StateFor(muted, percent / 100.0);

        /// <summary>The tooltip and the accessible value, in English; the caller translates it.</summary>
        public static string Describe(bool muted, int percent) => muted ? "Volume: muted" : "Volume: " + percent + " %";

        /// <summary>
        /// Roda addition (11 Dec 2026, 1629B; the owner: "Also add volume control. Vol 0 mutes, Vol 100 is full"): the
        /// percent a search-field volume command asks for, or null when the text is not one. "vol 40", "volume 40",
        /// "volum 40" (Norwegian), with or without a space first and a "%" after; 0 to 100 only. Whole words, so a
        /// file called "volcano 2" stays a search.
        /// </summary>
        public static int? Command(string text) => QuickCommands.Level(text, "vol", "volume", "volum");

        /// <summary>The order of the program list (2704B): playing ones first, then by name, system sounds last.</summary>
        public static int CompareProgram(bool aActive, string aName, bool aSystem, bool bActive, string bName, bool bSystem)
        {
            if (aSystem != bSystem) return aSystem ? 1 : -1;
            if (aActive != bActive) return aActive ? -1 : 1;
            return string.Compare(aName ?? "", bName ?? "", StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>The speaker a program's line names (4360A): the chosen one, or the one it plays on when the program itself
        /// went to another than the default; null when it follows the default.</summary>
        public static string SpeakerShown(string chosen, bool active, string playsOn, string defaultId) =>
            chosen ?? (active && playsOn != defaultId ? playsOn : null);

        /// <summary>The name to show for a program: the session's own display name if it is plain text, else the name
        /// found from the program (<paramref name="fallback"/>). Windows gives some names as resource references
        /// ("@%SystemRoot%\...,-100") that are no name at all.</summary>
        public static string ProgramName(string displayName, string fallback)
        {
            string d = (displayName ?? "").Trim();
            if (d.Length > 0 && d[0] != '@') return d;
            string f = (fallback ?? "").Trim();
            return f.Length > 0 ? f : "Program";
        }

        // Windows PnP software-device interface path format (mmdeviceapi.h: DEVINTERFACE_AUDIO_RENDER / CAPTURE).
        private const string MmDevApiToken = @"\\?\SWD#MMDEVAPI#";
        private const string RenderSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
        private const string CaptureSuffix = "#{2eef81be-33fa-4800-9670-1cd474972c3f}";

        /// <summary>The device id as the per-program setting wants it (render devices).</summary>
        public static string PolicyDeviceId(string endpointId) => MmDevApiToken + endpointId + RenderSuffix;

        /// <summary>The endpoint id back from the per-program setting's text; null for an empty text.</summary>
        public static string EndpointIdFromPolicy(string policyId)
        {
            if (string.IsNullOrEmpty(policyId)) return null;
            string id = policyId;
            if (id.StartsWith(MmDevApiToken, StringComparison.Ordinal)) id = id.Substring(MmDevApiToken.Length);
            if (id.EndsWith(RenderSuffix, StringComparison.OrdinalIgnoreCase)) id = id.Substring(0, id.Length - RenderSuffix.Length);
            else if (id.EndsWith(CaptureSuffix, StringComparison.OrdinalIgnoreCase)) id = id.Substring(0, id.Length - CaptureSuffix.Length);
            return id;
        }
    }
}
