// Roda addition (16 Dec 2026, decisions 3111B and 3112B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;

namespace Roda.Common.Garrio
{
    /// <summary>What Roda keeps for the Garrio engine in Windows Credential Manager. The engine never stores a secret or
    /// the history key (INTERFACE.md, section 2): Roda holds them and sends them over the pipe, the key when the engine
    /// reports ready and an account's password when it is asked for. Credential names are "&lt;prefix&gt;/history-key", "&lt;prefix&gt;/history-plain-confirmed" and
    /// "&lt;prefix&gt;/account/&lt;protocol&gt;/&lt;name&gt;".</summary>
    public sealed class GarrioSecrets
    {
        public const string DefaultPrefix = "Roda/Garrio";

        private readonly string _prefix;

        /// <param name="prefix">Tests pass a prefix of their own, so they never touch the real credentials.</param>
        public GarrioSecrets(string prefix = DefaultPrefix) { _prefix = prefix; }

        private string HistoryKeyTarget => _prefix + "/history-key";
        private string PlainConfirmedTarget => _prefix + "/history-plain-confirmed";
        private string AccountTarget(string protocol, string name) => _prefix + "/account/" + protocol + "/" + name;

        /// <summary>The archive's password, or null when the user has not made one.</summary>
        public string HistoryKey => WindowsCredentials.Read(HistoryKeyTarget);

        /// <summary>True when the user was warned and confirmed that history is kept unencrypted (a blank password, 3112).</summary>
        public bool HistoryPlainConfirmed => WindowsCredentials.Read(PlainConfirmedTarget) != null;

        /// <summary>What is held now: a key, the confirm for unencrypted history, or neither.</summary>
        public HistoryChoice Choice => HistoryKey != null ? HistoryChoice.Key : HistoryPlainConfirmed ? HistoryChoice.Plain : HistoryChoice.None;

        /// <summary>Raised after the user made, changed, chose a blank, or forgot the key (3230A). A <see cref="GarrioClient"/>
        /// that is connected opens history again with what is now held. Static: the screen and the client hold separate instances.</summary>
        public static event Action<GarrioSecrets> HistoryChanged;

        /// <summary>Stores the key and drops any earlier "unencrypted" confirm.</summary>
        public void SetHistoryKey(string key)
        {
            WindowsCredentials.Write(HistoryKeyTarget, key);
            WindowsCredentials.Delete(PlainConfirmedTarget);
            HistoryChanged?.Invoke(this);
        }

        /// <summary>3235A: stores <paramref name="newKey"/> only when <paramref name="oldKey"/> is the key held now. The engine
        /// cannot re-encrypt old archives yet, so they stay closed under the old key.</summary>
        public bool ChangeHistoryKey(string oldKey, string newKey)
        {
            string held = HistoryKey;
            if (held == null || !string.Equals(held, oldKey, StringComparison.Ordinal)) return false;
            SetHistoryKey(newKey);
            return true;
        }

        /// <summary>Records that the user was warned and confirmed unencrypted history. Call it only after that confirm.</summary>
        public void ConfirmPlainHistory()
        {
            WindowsCredentials.Delete(HistoryKeyTarget);
            WindowsCredentials.Write(PlainConfirmedTarget, "1");
            HistoryChanged?.Invoke(this);
        }

        /// <summary>Forgets the key and the confirm: history stays closed until the user chooses again.</summary>
        public void ForgetHistoryKey()
        {
            WindowsCredentials.Delete(HistoryKeyTarget);
            WindowsCredentials.Delete(PlainConfirmedTarget);
            HistoryChanged?.Invoke(this);
        }

        public string AccountSecret(string protocol, string name) => WindowsCredentials.Read(AccountTarget(protocol, name));
        public void SetAccountSecret(string protocol, string name, string secret) => WindowsCredentials.Write(AccountTarget(protocol, name), secret);
        public void ForgetAccountSecret(string protocol, string name) => WindowsCredentials.Delete(AccountTarget(protocol, name));
    }
}
