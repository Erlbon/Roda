// Roda addition (16 Dec 2026, decisions 3111B and 3112B; updated 20 Dec 2026 for Spoke-Ego 3850A-3858A).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using Roda.Common.Ego;

namespace Roda.Common.Garrio
{
    /// <summary>What Roda keeps for the Garrio engine. Backed by Spoke-Ego when an <see cref="ISecretStore"/> is
    /// supplied (with interim Windows Credential Manager fallback when Ego is not running), or directly by
    /// Windows Credential Manager when constructed with a test prefix.</summary>
    public sealed class GarrioSecrets
    {
        public const string DefaultPrefix = "Roda/Garrio";
        public const string EgoHistoryKeyId = "garrio/history-key";
        public const string EgoPlainConfirmedId = "garrio/history-plain-confirmed";
        public const string EgoNewKeyId = "garrio/history-key-new";

        /// <summary>Process-wide Spoke-Ego secret store wired at Roda startup (null in tests or when Ego is disabled).</summary>
        public static ISecretStore DefaultStore { get; set; }

        private readonly string _prefix;
        private readonly ISecretStore _store;

        /// <param name="prefix">Tests pass a prefix of their own, so they never touch the real credentials.</param>
        public GarrioSecrets(string prefix = DefaultPrefix)
        {
            _prefix = prefix;
            if (string.Equals(prefix, DefaultPrefix, StringComparison.Ordinal) && DefaultStore != null)
            {
                _store = DefaultStore;
                _store.GrantRevoked += e => GrantRevoked?.Invoke(e);
            }
        }

        /// <summary>Creates a GarrioSecrets backed by Spoke-Ego (or any <see cref="ISecretStore"/>).</summary>
        public GarrioSecrets(ISecretStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _prefix = DefaultPrefix;
            _store.GrantRevoked += e => GrantRevoked?.Invoke(e);
        }

        /// <summary>Raised when Spoke-Ego revokes a grant affecting Garrio.</summary>
        public event Action<EgoGrantRevokedEvent> GrantRevoked;

        private string HistoryKeyTarget => _prefix + "/history-key";
        private string PlainConfirmedTarget => _prefix + "/history-plain-confirmed";
        private string NewKeyTarget => _prefix + "/history-key-new";
        private string AccountTarget(string protocol, string name) => _prefix + "/account/" + protocol + "/" + name;
        private static string EgoAccountId(string protocol, string name) =>
            "garrio/account/" + EgoMigrator.SanitizePath(protocol + "/" + name);

        /// <summary>The archive's password, or null when the user has not made one.</summary>
        public string HistoryKey => _store != null
            ? _store.Read(EgoHistoryKeyId, "Open chat history archive")
            : WindowsCredentials.Read(HistoryKeyTarget);

        /// <summary>True when the user was warned and confirmed that history is kept unencrypted (a blank password, 3112).</summary>
        public bool HistoryPlainConfirmed => _store != null
            ? _store.Exists(EgoPlainConfirmedId)
            : WindowsCredentials.Read(PlainConfirmedTarget) != null;

        /// <summary>What is held now: a key, the confirm for unencrypted history, or neither.</summary>
        public HistoryChoice Choice => HistoryKey != null ? HistoryChoice.Key : HistoryPlainConfirmed ? HistoryChoice.Plain : HistoryChoice.None;

        /// <summary>True from the moment the user makes or chooses a key until the engine has opened history with it. Only then
        /// may the engine set aside history that the key cannot open (a key typed wrong moves nothing).</summary>
        public bool HistoryKeyIsNew => _store != null
            ? _store.Exists(EgoNewKeyId)
            : WindowsCredentials.Read(NewKeyTarget) != null;

        /// <summary>The engine has opened history with what is held now.</summary>
        public void HistoryKeyOpened()
        {
            if (HistoryKeyIsNew) SetKeyIsNew(false);
        }

        private void SetKeyIsNew(bool isNew)
        {
            if (_store != null)
            {
                if (isNew) _store.Write(EgoNewKeyId, "Chat history key is new", "1", "spoke-garrio");
                else _store.Delete(EgoNewKeyId);
            }
            else if (isNew) WindowsCredentials.Write(NewKeyTarget, "1");
            else WindowsCredentials.Delete(NewKeyTarget);
        }

        /// <summary>Raised after the user made, changed, chose a blank, or forgot the key (3230A). A <see cref="GarrioClient"/>
        /// that is connected opens history again with what is now held. Static: the screen and the client hold separate instances.</summary>
        public static event Action<GarrioSecrets> HistoryChanged;

        /// <summary>Stores a key the user just made or changed to, and drops any earlier "unencrypted" confirm.</summary>
        public void SetHistoryKey(string key) => StoreHistoryKey(key, isNew: true);

        /// <summary>Stores the key the user says the archives already have (3237A).</summary>
        public void EnterHistoryKey(string key) => StoreHistoryKey(key, isNew: false);

        private void StoreHistoryKey(string key, bool isNew)
        {
            SetKeyIsNew(isNew);   // before the key: whoever sees the key sees whether it is new
            if (_store != null)
            {
                _store.Write(EgoHistoryKeyId, "Chat history key", key, "spoke-garrio");
                _store.Delete(EgoPlainConfirmedId);
            }
            else
            {
                WindowsCredentials.Write(HistoryKeyTarget, key);
                WindowsCredentials.Delete(PlainConfirmedTarget);
            }
            HistoryChanged?.Invoke(this);
        }

        /// <summary>3235A: stores <paramref name="newKey"/> only when <paramref name="oldKey"/> is the key held now. The engine
        /// cannot re-encrypt old archives, so it sets them aside; they open again when the old key is given.</summary>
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
            SetKeyIsNew(true);
            if (_store != null)
            {
                _store.Delete(EgoHistoryKeyId);
                _store.Write(EgoPlainConfirmedId, "Chat history unencrypted confirm", "1", "spoke-garrio");
            }
            else
            {
                WindowsCredentials.Delete(HistoryKeyTarget);
                WindowsCredentials.Write(PlainConfirmedTarget, "1");
            }
            HistoryChanged?.Invoke(this);
        }

        /// <summary>Forgets the key and the confirm: history stays closed until the user chooses again.</summary>
        public void ForgetHistoryKey()
        {
            SetKeyIsNew(false);
            if (_store != null)
            {
                _store.Delete(EgoHistoryKeyId);
                _store.Delete(EgoPlainConfirmedId);
            }
            else
            {
                WindowsCredentials.Delete(HistoryKeyTarget);
                WindowsCredentials.Delete(PlainConfirmedTarget);
            }
            HistoryChanged?.Invoke(this);
        }

        public string AccountSecret(string protocol, string name) => _store != null
            ? _store.Read(EgoAccountId(protocol, name), "Sign in to chat account")
            : WindowsCredentials.Read(AccountTarget(protocol, name));

        public void SetAccountSecret(string protocol, string name, string secret)
        {
            if (_store != null)
                _store.Write(EgoAccountId(protocol, name), "Chat account " + protocol + "/" + name, secret, "spoke-garrio");
            else
                WindowsCredentials.Write(AccountTarget(protocol, name), secret);
        }

        public void ForgetAccountSecret(string protocol, string name)
        {
            if (_store != null)
                _store.Delete(EgoAccountId(protocol, name));
            else
                WindowsCredentials.Delete(AccountTarget(protocol, name));
        }
    }
}
