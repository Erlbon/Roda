// Roda addition (20 Dec 2026, cards 3850A-3858A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;

namespace Roda.Common.Ego
{
    /// <summary>
    /// Common secret-storage interface used by Roda parts (Garrio, Quaero, Machines).
    /// Backed by Spoke-Ego when ego-daemon is running, with interim Windows Credential Manager fallback when absent.
    /// </summary>
    public interface ISecretStore
    {
        bool IsEgoConnected { get; }
        /// <summary>Raised (on the connecting thread) each time Ego is connected, at start or after it was away.</summary>
        event Action Connected;
        event Action<EgoGrantRevokedEvent> GrantRevoked;
        event Action<EgoSecretChangedEvent> SecretChanged;

        string Read(string secretId, string reason = null);
        bool Exists(string secretId);
        void Write(string secretId, string label, string secret, string ownerCaller = null);
        void Delete(string secretId);

        /// <summary>True when <see cref="LockAway"/> can work now: Ego runs, and this PC has Windows Hello.</summary>
        bool CanLockAway { get; }
        /// <summary>Stores a secret that <see cref="Read"/> gives back only after Windows Hello. False when that cannot be done;
        /// nothing is stored then, and never outside Ego.</summary>
        bool LockAway(string secretId, string label, string secret);
    }
}
