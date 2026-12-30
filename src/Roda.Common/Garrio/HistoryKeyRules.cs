// Roda addition (16 Dec 2026, decisions 3230A-3239B, on top of 3111B and 3112B). Licensed under the Apache License 2.0, like the rest of this tree.
// The rules and the words of the history key's screens, with no window in them: what a typed key must be, how a key is
// made for the user, what the state line says, and which alert a state raises.
using System;
using System.Security.Cryptography;
using System.Text;

namespace Roda.Common.Garrio
{
    /// <summary>What Credential Manager holds about the history: a key, the recorded confirm for unencrypted history, or neither.</summary>
    public enum HistoryChoice { None, Key, Plain }

    /// <summary>The colour of the state line.</summary>
    public enum HistoryLevel { Neutral, Good, Warning, Bad }

    public sealed class HistoryStatus
    {
        public HistoryLevel Level { get; init; }
        public string Title { get; init; }
        public string Text { get; init; }
    }

    /// <summary>The alert a history state raises in the status panel (3231B, 3237A). Both have a button that opens the key screen.</summary>
    public sealed class HistoryAlertText
    {
        public string Title { get; init; }
        public string Message { get; init; }
        public bool Red { get; init; }
        public string ActionText { get; init; }
        public string SecondText { get; init; }
        /// <summary>True when the second button is "Forget key..." (it opens the forget confirm) and not "Later".</summary>
        public bool SecondForgets { get; init; }
    }

    public static class HistoryKeyRules
    {
        /// <summary>3233B: a typed key is at least this long. Length protects an archive; there is no rule about capitals or symbols.</summary>
        public const int MinLength = 10;

        /// <summary>Windows' credential store takes 2560 bytes, which is 1280 characters (WindowsCredentials.Write throws above it).</summary>
        private const int MaxLength = 1280;

        private const int StrongLength = 16;
        private const string KeyAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int GeneratedLength = 32;

        /// <summary>The line under a typed key (3233B): the problem that blocks "Make key", or null when the key may be used.
        /// A blank key is a separate, confirmed path (3236A), so an empty key is a problem here, never accepted.</summary>
        public static string Problem(string key, string again)
        {
            if (string.IsNullOrEmpty(key)) return "Type a key.";
            if (key.Length < MinLength) return "Too short. Use at least 10 characters. A few words in a row make a good, easy key.";
            if (key.Length > MaxLength) return "Too long. Use at most 1280 characters.";
            if (!string.Equals(key, again, StringComparison.Ordinal)) return "The two keys are not the same.";
            return null;
        }

        /// <summary>The hint that never blocks (3233B): null for a key too short to judge, else how it reads.</summary>
        public static string Strength(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length < MinLength) return null;
            return key.Length >= StrongLength ? "Strong." : "Long enough. Longer is stronger.";
        }

        /// <summary>3232C: "Make one for me": a long random key, 32 symbols from an alphabet with no look-alikes, in groups of four.</summary>
        public static string GenerateKey()
        {
            var sb = new StringBuilder(GeneratedLength + GeneratedLength / 4);
            for (int i = 0; i < GeneratedLength; i++)
            {
                if (i > 0 && i % 4 == 0) sb.Append('-');
                sb.Append(KeyAlphabet[RandomNumberGenerator.GetInt32(KeyAlphabet.Length)]);
            }
            return sb.ToString();
        }

        /// <summary>The state line (3239B). <paramref name="engine"/> is the client's word; with no engine connected
        /// (Unknown) Roda can only say what it holds.</summary>
        /// <param name="secondChance">True when Spoke-Ego still has a forgotten key.</param>
        public static HistoryStatus Describe(GarrioHistoryState engine, HistoryChoice stored, bool secondChance = false)
        {
            if (secondChance && stored == HistoryChoice.None && engine != GarrioHistoryState.OpenEncrypted)
                return new HistoryStatus { Level = HistoryLevel.Warning, Title = "History closed: you forgot the key",
                    Text = "Spoke-Ego still has the key, and gives it back after Windows Hello. New chats are not being saved." };
            switch (engine)
            {
                case GarrioHistoryState.KeyNeeded:
                    return NeedKey();
                case GarrioHistoryState.WrongKey:
                    return new HistoryStatus { Level = HistoryLevel.Bad, Title = "History closed: wrong key",
                        Text = "The stored key does not open your archives. Enter the right one." };
                case GarrioHistoryState.Unreadable:
                    return new HistoryStatus { Level = HistoryLevel.Bad, Title = "History closed: a saved file could not be read",
                        Text = "The file is damaged or in use. Your key is not the problem. New chats are lost if Garrio stops." };
                case GarrioHistoryState.KeyRefused:
                    return new HistoryStatus { Level = HistoryLevel.Bad, Title = "History closed: the key was not handed out",
                        Text = "Spoke-Ego did not give Roda the key: it is not running, you said no, or Windows Hello failed. The key is kept, and Roda asks for it again when Spoke-Ego or Garrio starts." };
                case GarrioHistoryState.OpenEncrypted:
                    return new HistoryStatus { Level = HistoryLevel.Good, Title = "History open, encrypted",
                        Text = "Your chats are saved and locked with your key." };
                case GarrioHistoryState.OpenPlain:
                    return Plain("Your chats are saved, but anyone who can open your files can read them. Make a key to lock them.");
            }
            switch (stored)
            {
                case HistoryChoice.Key:
                    return new HistoryStatus { Level = HistoryLevel.Neutral, Title = "History key set",
                        Text = "Garrio is not running. When it starts, Roda opens your history with this key." };
                case HistoryChoice.Plain:
                    return Plain("Garrio is not running. When it starts, your chats are saved, and anyone who can open your files can read them. Make a key to lock them.");
                default:
                    return NeedKey();
            }
        }

        private static HistoryStatus NeedKey() => new HistoryStatus { Level = HistoryLevel.Warning, Title = "No history key yet",
            Text = "Chats are not being saved. Make a key to start." };

        private static HistoryStatus Plain(string text) => new HistoryStatus { Level = HistoryLevel.Warning, Title = "History open, unencrypted", Text = text };

        /// <summary>The alert while the key that Roda made has no copy outside this PC.</summary>
        public static HistoryAlertText CopyAlert() => new HistoryAlertText { Title = "Save a copy of your chat key",
            Message = "Roda made a key that locks your saved chats, and Spoke-Ego keeps it. If something happens to this PC, only your own copy can open them.",
            ActionText = "Show the key...", SecondText = "Later" };

        /// <summary>The alert a state raises, or null when it raises none (3231B, 3237A).</summary>
        public static HistoryAlertText AlertFor(GarrioHistoryState state)
        {
            switch (state)
            {
                case GarrioHistoryState.KeyNeeded:
                    return new HistoryAlertText { Title = "Chat history is not being saved",
                        Message = "Garrio needs a history key before it can keep your chats.",
                        ActionText = "Make a key...", SecondText = "Later" };
                case GarrioHistoryState.WrongKey:
                    return new HistoryAlertText { Title = "Chat history is closed: wrong key",
                        Message = "Your chats are not being saved right now.", Red = true,
                        ActionText = "Enter the key...", SecondText = "Forget key...", SecondForgets = true };
                case GarrioHistoryState.KeyRefused:
                    HistoryStatus refused = Describe(state, HistoryChoice.Key);   // yellow: the key is kept, and Roda asks again when Spoke-Ego or Garrio starts
                    return new HistoryAlertText { Title = refused.Title, Message = refused.Text };
                case GarrioHistoryState.Unreadable:
                    return new HistoryAlertText { Title = "Chat history is closed: a saved file could not be read",
                        Message = "The file is damaged or in use. Your key is not the problem. New chats are lost if Garrio stops.", Red = true };
                default:
                    return null;
            }
        }
    }
}
