// Roda addition (new file, 7 Dec 2026, 2130B+A, 2132B, 2133B, 2149A). Licensed under the Apache License 2.0.
// Which icons the AI screen's secondary bar shows, in which order. One icon per session (the client's icon with a
// state dot), waiting first, then working, then done; done ones dim after 10 minutes. Then one plain icon per AI
// window that has no session. At most six; the rest behind "+n". Plain C#, tested.

// Moved from the AI desktop into the shared base, 7 Dec 2026 (2295A). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using Roda.Ai;

namespace Roda.FeatureDesktops
{
    public sealed class BarIcon
    {
        /// <summary>The session, or null for a plain window icon.</summary>
        public AiSession Session { get; set; }
        public long Hwnd { get; set; }
        /// <summary>The client's profile id, for its icon.</summary>
        public string Client { get; set; }
        /// <summary>The state for the dot; null for a plain window icon.</summary>
        public AiState? State { get; set; }
        /// <summary>2132B: done for more than ten minutes.</summary>
        public bool Dim { get; set; }
        /// <summary>The words on hover and in the menu.</summary>
        public string Label { get; set; }
    }

    public sealed class AiWindowInfo
    {
        public long Hwnd { get; set; }
        public string Client { get; set; }
        public string ClientName { get; set; }
        public string Title { get; set; }
    }

    public static class BarIcons
    {
        public const int MaxShown = 6;
        public static readonly TimeSpan DimAfter = TimeSpan.FromMinutes(10);

        public static int Rank(AiState s) => s switch { AiState.Waiting => 0, AiState.Working => 1, _ => 2 };

        public static string StateWords(AiState s) => s switch
        {
            AiState.Waiting => "waiting for you",
            AiState.Working => "working",
            _ => "done",
        };

        /// <summary>Every icon in bar order (sessions by state, then windows without a session).</summary>
        public static List<BarIcon> All(IEnumerable<AiSession> sessions, IEnumerable<AiWindowInfo> windows, DateTime now,
                                        Func<string, string> clientName = null)
        {
            var list = new List<BarIcon>();
            var withSession = new HashSet<long>();
            foreach (AiSession s in (sessions ?? Enumerable.Empty<AiSession>())
                         .Where(s => s.State != AiState.Ended)
                         .OrderBy(s => Rank(s.State))
                         .ThenBy(s => s.FirstSeen))
            {
                if (s.Hwnd != 0) withSession.Add(s.Hwnd);
                string client = clientName?.Invoke(s.Client) ?? s.Client ?? "AI";
                list.Add(new BarIcon
                {
                    Session = s,
                    Hwnd = s.Hwnd,
                    Client = s.Client,
                    State = s.State,
                    Dim = s.State == AiState.Done && now - s.Since > DimAfter,
                    // 2130: sessions are not told apart by name; the client and the state say enough
                    Label = client + ": " + StateWords(s.State),
                });
            }
            foreach (AiWindowInfo w in windows ?? Enumerable.Empty<AiWindowInfo>())
            {
                if (withSession.Contains(w.Hwnd)) continue;
                list.Add(new BarIcon { Hwnd = w.Hwnd, Client = w.Client, Label = w.ClientName ?? w.Client ?? "AI" });
            }
            return list;
        }

        /// <summary>2133B: the first six, and how many wait behind "+n".</summary>
        public static (List<BarIcon> Shown, int More) Split(List<BarIcon> all, int max = MaxShown)
        {
            if (all.Count <= max) return (all, 0);
            return (all.Take(max).ToList(), all.Count - max);
        }
    }
}
#endif
