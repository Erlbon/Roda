// Roda addition (new file, 7 Dec 2026, 1977A). Licensed under the Apache License 2.0.
// The open AI sessions and their states, as the clients' hooks report them. The menu bar draws one icon per session;
// the action centre gets an alert while a session waits for you. Plain C#: the caller passes the time and says which
// windows still exist, so it is tested without Roda.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Ai
{
    public sealed class AiSession
    {
        public string Id { get; internal set; }
        public string Client { get; internal set; }
        public string Cwd { get; internal set; }
        /// <summary>The name shown on hover: the name the hook gave, else the project folder's name, else the client's.</summary>
        public string Name { get; internal set; }
        public AiState State { get; internal set; }
        /// <summary>When the session entered its present state.</summary>
        public DateTime Since { get; internal set; }
        public DateTime FirstSeen { get; internal set; }
        /// <summary>The last message from the session, whether or not its state changed.</summary>
        public DateTime LastSeen { get; internal set; }
        public long Hwnd { get; internal set; }
        public int Pid { get; internal set; }
    }

    /// <summary>A session's state changed; Old is null for a new session, New is Ended when it left.</summary>
    public sealed class AiStateChange
    {
        public AiSession Session { get; set; }
        public AiState? Old { get; set; }
        public AiState New { get; set; }

        public bool StartedWaiting => New == AiState.Waiting && Old != AiState.Waiting;
        public bool StoppedWaiting => Old == AiState.Waiting && New != AiState.Waiting;
    }

    public sealed class AiSessions
    {
        /// <summary>At most this many sessions are kept; the one heard from longest ago goes first.</summary>
        public const int MaxSessions = 32;

        private readonly Dictionary<string, AiSession> _byKey = new Dictionary<string, AiSession>(StringComparer.Ordinal);
        private readonly Func<string, string> _clientName;

        /// <param name="clientName">The display name of a client id (from its profile), or null.</param>
        public AiSessions(Func<string, string> clientName = null) { _clientName = clientName; }

        public event Action<AiStateChange> Changed;

        /// <summary>In the order they first appeared, so icons keep their places.</summary>
        public IReadOnlyList<AiSession> All => _byKey.Values.OrderBy(s => s.FirstSeen).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();

        public AiSession Find(string client, string id) =>
            _byKey.TryGetValue(Key(client, id), out var s) ? s : null;

        private static string Key(string client, string id) => (client ?? "").ToLowerInvariant() + "\n" + id;

        /// <summary>Applies one message; returns the change, or null when nothing changed that anyone shows.</summary>
        public AiStateChange Apply(AiStateMessage m, DateTime now)
        {
            if (m == null || string.IsNullOrWhiteSpace(m.Session)) return null;
            string key = Key(m.Client, m.Session);
            _byKey.TryGetValue(key, out AiSession s);

            if (m.State == AiState.Ended)
            {
                if (s == null) return null;
                _byKey.Remove(key);
                return Raise(new AiStateChange { Session = s, Old = s.State, New = AiState.Ended });
            }

            AiState? old = s?.State;
            if (s == null)
            {
                if (_byKey.Count >= MaxSessions)
                {
                    var oldest = _byKey.OrderBy(kv => kv.Value.LastSeen).First();
                    _byKey.Remove(oldest.Key);
                    Raise(new AiStateChange { Session = oldest.Value, Old = oldest.Value.State, New = AiState.Ended });
                }
                s = new AiSession { Id = m.Session, Client = m.Client, FirstSeen = now };
                _byKey[key] = s;
            }
            s.LastSeen = now;
            if (!string.IsNullOrEmpty(m.Cwd)) s.Cwd = m.Cwd;
            if (m.Hwnd != 0) { s.Hwnd = m.Hwnd; s.Pid = m.Pid; }
            s.Name = NameFor(m, s);
            if (old == m.State) return null;
            s.State = m.State;
            s.Since = now;
            return Raise(new AiStateChange { Session = s, Old = old, New = m.State });
        }

        /// <summary>Takes off the sessions whose window has closed. windowAlive is asked once per session with a window.</summary>
        public int RemoveClosed(Func<long, bool> windowAlive)
        {
            var gone = _byKey.Where(kv => kv.Value.Hwnd != 0 && !windowAlive(kv.Value.Hwnd)).ToList();
            foreach (var kv in gone)
            {
                _byKey.Remove(kv.Key);
                Raise(new AiStateChange { Session = kv.Value, Old = kv.Value.State, New = AiState.Ended });
            }
            return gone.Count;
        }

        private string NameFor(AiStateMessage m, AiSession s)
        {
            if (!string.IsNullOrWhiteSpace(m.Name)) return m.Name;
            if (!string.IsNullOrWhiteSpace(s.Name) && s.Name != Fallback(s)) return s.Name;
            string folder = FolderName(s.Cwd);
            return folder ?? Fallback(s);
        }

        private string Fallback(AiSession s)
        {
            string client = (s.Client != null ? _clientName?.Invoke(s.Client) : null) ?? s.Client ?? "AI";
            string shortId = s.Id.Length > 8 ? s.Id.Substring(0, 8) : s.Id;
            return client + " " + shortId;
        }

        /// <summary>The last part of a folder path ("C:\Code\Roda\" gives "Roda"), or null.</summary>
        public static string FolderName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string t = path.Trim().TrimEnd('\\', '/');
            if (t.Length == 0) return null;
            int cut = Math.Max(t.LastIndexOf('\\'), t.LastIndexOf('/'));
            string last = cut >= 0 ? t.Substring(cut + 1) : t;
            return last.Length == 0 || last.EndsWith(":", StringComparison.Ordinal) ? t : last;
        }

        private AiStateChange Raise(AiStateChange c)
        {
            Changed?.Invoke(c);
            return c;
        }
    }
}
