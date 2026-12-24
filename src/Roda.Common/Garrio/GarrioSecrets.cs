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
        public const string EgoOldHistoryKeyId = "garrio/history-key-old";
        public const string EgoPlainConfirmedId = "garrio/history-plain-confirmed";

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
                _store.Connected += () => EgoConnected?.Invoke();
            }
        }

        /// <summary>Creates a GarrioSecrets backed by Spoke-Ego (or any <see cref="ISecretStore"/>).</summary>
        public GarrioSecrets(ISecretStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _prefix = DefaultPrefix;
            _store.GrantRevoked += e => GrantRevoked?.Invoke(e);
            _store.Connected += () => EgoConnected?.Invoke();
        }

        /// <summary>Raised each time Spoke-Ego is connected, at start or after it was away.</summary>
        public event Action EgoConnected;

        /// <summary>Raised when Spoke-Ego revokes a grant affecting Garrio.</summary>
        public event Action<EgoGrantRevokedEvent> GrantRevoked;

        private string HistoryKeyTarget => _prefix + "/history-key";
        private string OldHistoryKeyTarget => _prefix + "/history-key-old";
        private string PlainConfirmedTarget => _prefix + "/history-plain-confirmed";
        private string AccountTarget(string protocol, string name) => _prefix + "/account/" + protocol + "/" + name;
        private static string EgoAccountId(string protocol, string name) =>
            "garrio/account/" + EgoMigrator.SanitizePath(protocol + "/" + name);

        /// <summary>The archive's password, or null when the user has not made one or Spoke-Ego did not hand it out
        /// (see <see cref="HistoryKeyHeld"/>).</summary>
        public string HistoryKey => _store != null
            ? _store.Read(EgoHistoryKeyId, "Open chat history archive")
            : WindowsCredentials.Read(HistoryKeyTarget);

        /// <summary>The key before <see cref="HistoryKey"/>, held from a change of key until the engine has moved every saved
        /// chat to the new one; null when no change waits for that.</summary>
        public string OldHistoryKey => !KeyChangeWaits ? null
            : _store != null ? _store.Read(EgoOldHistoryKeyId, "Move the saved chats to the new key")
            : WindowsCredentials.Read(OldHistoryKeyTarget);

        /// <summary>True while a change of key waits for the engine, also when Ego does not give the old key.</summary>
        public bool KeyChangeWaits => _store != null
            ? _store.Exists(EgoOldHistoryKeyId)
            : WindowsCredentials.Read(OldHistoryKeyTarget) != null;

        /// <summary>The engine has moved every saved chat to the new key, or the old key turned out to open none.</summary>
        public void ForgetOldHistoryKey()
        {
            if (!KeyChangeWaits) return;
            if (_store != null) _store.Delete(EgoOldHistoryKeyId);
            else WindowsCredentials.Delete(OldHistoryKeyTarget);
        }

        /// <summary>True when the user was warned and confirmed that history is kept unencrypted (a blank password, 3112).</summary>
        public bool HistoryPlainConfirmed => _store != null
            ? _store.Exists(EgoPlainConfirmedId)
            : WindowsCredentials.Read(PlainConfirmedTarget) != null;

        /// <summary>True when a key is stored, whether or not Spoke-Ego would hand it out now. It never asks the person.</summary>
        public bool HistoryKeyHeld => _store != null
            ? _store.Exists(EgoHistoryKeyId)
            : WindowsCredentials.Read(HistoryKeyTarget) != null;

        /// <summary>What is held now: a key, the confirm for unencrypted history, or neither. It does not read the key, so it
        /// never asks the person, and a refused key is still a key (before 24 Dec 2026 it read the key: opening Settings
        /// asked for it, and after a Deny the page offered to make a new key over the real one).</summary>
        public HistoryChoice Choice => HistoryKeyHeld ? HistoryChoice.Key : HistoryPlainConfirmed ? HistoryChoice.Plain : HistoryChoice.None;

        /// <summary>Raised after the user made, changed, chose a blank, or forgot the key (3230A). A <see cref="GarrioClient"/>
        /// that is connected opens history again with what is now held. Static: the screen and the client hold separate instances.</summary>
        public static event Action<GarrioSecrets> HistoryChanged;

        /// <summary>Stores the key and drops any earlier "unencrypted" confirm.</summary>
        public void SetHistoryKey(string key)
        {
            ForgetOldHistoryKey();
            StoreHistoryKey(key);
        }

        private void StoreHistoryKey(string key)
        {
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

        /// <summary>3235A: stores <paramref name="newKey"/> only when <paramref name="oldKey"/> is the key held now and
        /// the change before this one is finished. The old key is kept, and kept first, until the engine has moved the saved chats.</summary>
        public bool ChangeHistoryKey(string oldKey, string newKey)
        {
            string held = HistoryKey;
            if (held == null || !string.Equals(held, oldKey, StringComparison.Ordinal) || KeyChangeWaits) return false;
            if (string.Equals(oldKey, newKey, StringComparison.Ordinal)) return true;
            if (_store != null) _store.Write(EgoOldHistoryKeyId, "Chat history key before the change", oldKey, "spoke-garrio");
            else WindowsCredentials.Write(OldHistoryKeyTarget, oldKey);
            StoreHistoryKey(newKey);
            return true;
        }

        /// <summary>Records that the user was warned and confirmed unencrypted history. Call it only after that confirm.</summary>
        public void ConfirmPlainHistory()
        {
            ForgetOldHistoryKey();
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
            ForgetOldHistoryKey();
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
