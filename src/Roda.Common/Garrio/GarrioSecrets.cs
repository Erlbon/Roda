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
        public const string EgoNewHistoryKeyId = "garrio/history-key-new";
        public const string EgoForgottenHistoryKeyId = "garrio/history-key-forgotten";
        public const string EgoShownHistoryKeyId = "garrio/history-key-shown";
        public const string ForgottenHistoryKeyLabel = "Forgotten chat history key";
        public const string EgoPlainConfirmedId = "garrio/history-plain-confirmed";
        public const string EgoHistoryDecidedId = "garrio/history-decided";
        public const string EgoKeyNotCopiedId = "garrio/history-key-not-copied";
        public const string EgoLoginKeyId = "garrio/login-key";
        public const string LoginKeyLabel = "Key to the logins of WhatsApp, Messenger and Instagram";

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
        private string NewHistoryKeyTarget => _prefix + "/history-key-new";
        private string PlainConfirmedTarget => _prefix + "/history-plain-confirmed";
        private string HistoryDecidedTarget => _prefix + "/history-decided";
        private string KeyNotCopiedTarget => _prefix + "/history-key-not-copied";
        private string LoginKeyTarget => _prefix + "/login-key";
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

        /// <summary>True from when the user makes a key (or chooses none) until the engine has opened history with it. Only
        /// then may the engine set aside chats that have another key; a key typed wrong moves nothing.</summary>
        public bool HistoryKeyIsNew => _store != null
            ? _store.Exists(EgoNewHistoryKeyId)
            : WindowsCredentials.Read(NewHistoryKeyTarget) != null;

        /// <summary>The engine has opened history with what is held now.</summary>
        public void HistoryKeyOpened()
        {
            if (HistoryKeyIsNew) SetKeyIsNew(false);
            if (!HistoryDecided) SetNote(EgoHistoryDecidedId, HistoryDecidedTarget, "Chat history was set up", true);
        }

        private void SetKeyIsNew(bool isNew) => SetNote(EgoNewHistoryKeyId, NewHistoryKeyTarget, "Chat history key is new", isNew);

        private void SetNote(string egoId, string target, string label, bool on)
        {
            if (_store != null)
            {
                if (on) _store.Write(egoId, label, "1", "spoke-garrio");
                else _store.Delete(egoId);
            }
            else if (on) WindowsCredentials.Write(target, "1");
            else WindowsCredentials.Delete(target);
        }

        // Stays when the key is forgotten, or deleted in Ego: only a history nobody ever decided about gets a key by itself
        private bool HistoryDecided => _store != null
            ? _store.Exists(EgoHistoryDecidedId)
            : WindowsCredentials.Read(HistoryDecidedTarget) != null;

        /// <summary>True from when Roda made the key by itself until the user has a copy of it.</summary>
        public bool KeyNotCopied => _store != null
            ? _store.Exists(EgoKeyNotCopiedId)
            : WindowsCredentials.Read(KeyNotCopiedTarget) != null;

        /// <summary>The user says they have a copy of the key that Roda made.</summary>
        public void KeyCopied()
        {
            SetNote(EgoKeyNotCopiedId, KeyNotCopiedTarget, null, false);
            HistoryChanged?.Invoke(this);
        }

        /// <summary>Makes the first key by itself and keeps it in Spoke-Ego (the owner, 30 Dec 2026). False, with nothing made, when
        /// Ego is not there or when the user ever had a key or chose none. The key is not marked as new: chats that are
        /// already locked with another key must close the history and not be set aside.</summary>
        public bool MakeFirstHistoryKey()
        {
            if (Choice != HistoryChoice.None || ForgottenKeyHeld || HistoryDecided || _store?.IsEgoConnected != true) return false;
            try
            {
                KeepHistoryKey(HistoryKeyRules.GenerateKey());
                SetNote(EgoKeyNotCopiedId, KeyNotCopiedTarget, "Chat history key has no copy yet", true);
                return true;
            }
            catch (EgoRpcException) { return false; }   // Ego refused to keep it: the user is asked, as without Ego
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

        /// <summary>Stores a key the user just made and drops any earlier "unencrypted" confirm.</summary>
        public void SetHistoryKey(string key)
        {
            ForgetOldHistoryKey();
            SetKeyIsNew(true);   // before the key: whoever sees the key sees whether it is new
            StoreHistoryKey(key);
            EndSecondChance();
        }

        /// <summary>Stores the key that the user says the saved chats already have (3237A).</summary>
        public void EnterHistoryKey(string key)
        {
            ForgetOldHistoryKey();
            SetKeyIsNew(false);
            StoreHistoryKey(key);
        }

        private void StoreHistoryKey(string key)
        {
            KeepHistoryKey(key);
            SetNote(EgoKeyNotCopiedId, KeyNotCopiedTarget, null, false);   // the user typed or saw this one
            HistoryChanged?.Invoke(this);
        }

        private void KeepHistoryKey(string key)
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
            SetNote(EgoHistoryDecidedId, HistoryDecidedTarget, "Chat history was set up", true);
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
            SetNote(EgoHistoryDecidedId, HistoryDecidedTarget, "Chat history was set up", true);
            SetNote(EgoKeyNotCopiedId, KeyNotCopiedTarget, null, false);
            EndSecondChance();
            HistoryChanged?.Invoke(this);
        }

        /// <summary>True when a forgotten key can be kept for a second chance: Spoke-Ego runs, and this PC has Windows Hello.</summary>
        public bool CanKeepForgottenKey => _store != null && _store.CanLockAway;

        /// <summary>True when Spoke-Ego holds a forgotten key that <see cref="ReopenWithForgottenKey"/> can get back.</summary>
        public bool ForgottenKeyHeld => _store != null && _store.Exists(EgoForgottenHistoryKeyId);

        /// <summary>Forgets the key as <see cref="ForgetHistoryKey"/> does, but Spoke-Ego keeps it behind Windows Hello. False,
        /// with nothing forgotten, when Ego cannot keep it or did not hand it out.</summary>
        public bool ForgetHistoryKeyForNow()
        {
            string key = HistoryKey;
            string old = OldHistoryKey;
            if (key == null || (old == null && KeyChangeWaits)) return false;
            // After an unfinished change some chats still have the old key; no key has a line break in it
            if (!_store.LockAway(EgoForgottenHistoryKeyId, ForgottenHistoryKeyLabel, old == null ? key : key + "\n" + old)) return false;
            DropHistoryKey();
            return true;
        }

        /// <summary>Gets the forgotten key back after Windows Hello and opens history with it. False when Ego did not give it.</summary>
        public bool ReopenWithForgottenKey()
        {
            string[] kept = _store.Read(EgoForgottenHistoryKeyId, "Open your saved chats again")?.Split('\n');
            if (kept == null) return false;
            if (kept.Length > 1) _store.Write(EgoOldHistoryKeyId, "Chat history key before the change", kept[1], "spoke-garrio");
            StoreHistoryKey(kept[0]);
            _store.Delete(EgoForgottenHistoryKeyId);
            return true;
        }

        // Only once its replacement is stored: until then the user can still turn back
        private void EndSecondChance()
        {
            if (ForgottenKeyHeld) _store.Delete(EgoForgottenHistoryKeyId);
        }

        /// <summary>Ends the second chance: nobody can open the chats of the forgotten key any more.</summary>
        public void DeleteForgottenKey()
        {
            _store.Delete(EgoForgottenHistoryKeyId);
            HistoryChanged?.Invoke(this);
        }

        /// <summary>The key held now, for a person who no longer remembers it; null when Windows Hello did not pass. Ego asks for
        /// Windows Hello only when it hands out a secret with that rule, so it does that with a copy that is gone at once.</summary>
        public string HistoryKeyAfterWindowsHello()
        {
            string key = HistoryKey;
            if (key == null || !_store.LockAway(EgoShownHistoryKeyId, "Chat history key", key)) return null;
            try { return _store.Read(EgoShownHistoryKeyId, "Show the chat history key"); }
            finally { _store.Delete(EgoShownHistoryKeyId); }
        }

        /// <summary>Forgets the key and the confirm for good: history stays closed until the user chooses again.</summary>
        public void ForgetHistoryKey()
        {
            EndSecondChance();
            DropHistoryKey();
        }

        private void DropHistoryKey()
        {
            ForgetOldHistoryKey();
            SetKeyIsNew(false);
            SetNote(EgoKeyNotCopiedId, KeyNotCopiedTarget, null, false);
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

        /// <summary>The key to the engine's login files, or null when there is none or Spoke-Ego did not hand it out (see
        /// <see cref="LoginKeyHeld"/>).</summary>
        public string LoginKey => _store != null
            ? _store.Read(EgoLoginKeyId, "Sign in to WhatsApp, Messenger and Instagram")
            : WindowsCredentials.Read(LoginKeyTarget);

        public bool LoginKeyHeld => _store != null ? _store.Exists(EgoLoginKeyId) : WindowsCredentials.Read(LoginKeyTarget) != null;

        public bool EgoIsConnected => _store?.IsEgoConnected == true;

        /// <summary>Makes a key to the login files and gives it back once Spoke-Ego has it: files locked with a key that nobody
        /// kept are lost. Null when Ego is not there or did not keep it.</summary>
        public string MakeLoginKey()
        {
            if (!EgoIsConnected) return null;
            string key = HistoryKeyRules.GenerateKey();
            try { _store.Write(EgoLoginKeyId, LoginKeyLabel, key, "spoke-garrio"); }
            catch (EgoRpcException) { return null; }
            return EgoIsConnected && LoginKey == key ? key : null;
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
