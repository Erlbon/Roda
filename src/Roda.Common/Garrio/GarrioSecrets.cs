// Roda addition (16 Dec 2026, decisions 3111B and 3112B). Licensed under the Apache License 2.0, like the rest of this tree.
namespace Roda.Common.Garrio
{
    /// <summary>What Roda keeps for the Garrio engine in Windows Credential Manager. The engine never stores a secret or
    /// the history key (INTERFACE.md, section 2): Roda holds them and sends them over the pipe when the engine reports
    /// ready. Credential names are "&lt;prefix&gt;/history-key", "&lt;prefix&gt;/history-plain-confirmed" and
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

        /// <summary>Stores the key and drops any earlier "unencrypted" confirm.</summary>
        public void SetHistoryKey(string key)
        {
            WindowsCredentials.Write(HistoryKeyTarget, key);
            WindowsCredentials.Delete(PlainConfirmedTarget);
        }

        /// <summary>Records that the user was warned and confirmed unencrypted history. Call it only after that confirm.</summary>
        public void ConfirmPlainHistory()
        {
            WindowsCredentials.Delete(HistoryKeyTarget);
            WindowsCredentials.Write(PlainConfirmedTarget, "1");
        }

        /// <summary>Forgets the key and the confirm: history stays closed until the user chooses again.</summary>
        public void ForgetHistoryKey()
        {
            WindowsCredentials.Delete(HistoryKeyTarget);
            WindowsCredentials.Delete(PlainConfirmedTarget);
        }

        public string AccountSecret(string protocol, string name) => WindowsCredentials.Read(AccountTarget(protocol, name));
        public void SetAccountSecret(string protocol, string name, string secret) => WindowsCredentials.Write(AccountTarget(protocol, name), secret);
        public void ForgetAccountSecret(string protocol, string name) => WindowsCredentials.Delete(AccountTarget(protocol, name));
    }
}
