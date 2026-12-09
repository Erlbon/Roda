// Roda addition (new file, 7 Dec 2026, 1981C, 1986A, 2139A). Licensed under the Apache License 2.0.
// Where "Send to AI" goes. Without an AI desktop: the AI window used last (2139A: none used yet, the list opens). With
// Shift held: a list of the open AI windows and sessions, Roda's best guess first, marked "matches the window you
// grabbed" (1986A). The best guess compares a session's project folder with the grabbed window's title; Roda never
// sends to the guess by itself. Plain C#: the caller finds the windows.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Ai
{
    public sealed class SendTarget
    {
        public long Hwnd { get; set; }
        /// <summary>The window's title now.</summary>
        public string Title { get; set; }
        public ClientProfile Client { get; set; }
        /// <summary>The session in that window (terminal tools with hooks), or null.</summary>
        public AiSession Session { get; set; }
        /// <summary>When the window was last in front, or null when never seen in front.</summary>
        public DateTime? LastUsed { get; set; }
        /// <summary>Set by Order: the best guess for the grabbed window.</summary>
        public bool BestGuess { get; set; }

        public SendTakes Takes => Client?.Takes ?? SendTakes.Picture;

        /// <summary>The list line: the client, then the window's title; a session adds its project folder.</summary>
        public string Label
        {
            get
            {
                string client = Client?.Name ?? "AI";
                string title = string.IsNullOrWhiteSpace(Title) ? null : Title.Trim();
                string folder = AiSessions.FolderName(Session?.Cwd);
                string text = title == null || title == client ? client : client + ": " + title;
                if (folder != null && (title == null || title.IndexOf(folder, StringComparison.OrdinalIgnoreCase) < 0))
                    text += " (" + folder + ")";
                return text;
            }
        }
    }

    public static class SendTargets
    {
        /// <summary>How well a target matches the grabbed window's title: 2 the project's full path is in it, 1 its
        /// folder's name is, as a whole word; 0 no match.</summary>
        public static int Match(SendTarget t, string grabbedTitle)
        {
            string cwd = t?.Session?.Cwd;
            if (string.IsNullOrWhiteSpace(cwd) || string.IsNullOrWhiteSpace(grabbedTitle)) return 0;
            string path = cwd.Trim().TrimEnd('\\', '/');
            if (path.Length > 3 && (grabbedTitle.IndexOf(path, StringComparison.OrdinalIgnoreCase) >= 0
                                    || grabbedTitle.IndexOf(path.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase) >= 0)) return 2;
            string folder = AiSessions.FolderName(cwd);
            if (folder == null || folder.Length < 3) return 0;
            return HasWord(grabbedTitle, folder) ? 1 : 0;
        }

        private static bool HasWord(string text, string word)
        {
            for (int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0;
                 at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                bool startOk = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                int end = at + word.Length;
                bool endOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (startOk && endOk) return true;
            }
            return false;
        }

        /// <summary>The list as shown: the best guess first (marked), then the rest, used most recently first.
        /// grabbedHwnd is the grabbed window itself, which is never a guess for its own picture.</summary>
        public static List<SendTarget> Order(IEnumerable<SendTarget> targets, string grabbedTitle, long grabbedHwnd = 0)
        {
            var list = (targets ?? Enumerable.Empty<SendTarget>()).Where(t => t != null).ToList();
            foreach (var t in list) t.BestGuess = false;
            var byUse = list.OrderByDescending(t => t.LastUsed ?? DateTime.MinValue)
                            .ThenBy(t => t.Client?.Name ?? "", StringComparer.CurrentCultureIgnoreCase)
                            .ToList();
            SendTarget guess = byUse.Where(t => t.Hwnd != grabbedHwnd || grabbedHwnd == 0)
                                    .Select(t => (t, score: Match(t, grabbedTitle)))
                                    .Where(x => x.score > 0)
                                    .OrderByDescending(x => x.score)
                                    .Select(x => x.t)
                                    .FirstOrDefault();
            if (guess == null) return byUse;
            guess.BestGuess = true;
            byUse.Remove(guess);
            byUse.Insert(0, guess);
            return byUse;
        }

        /// <summary>The AI window used last, or null when none of them has been in front yet (2139A: then the list).</summary>
        public static SendTarget LastUsed(IEnumerable<SendTarget> targets) =>
            (targets ?? Enumerable.Empty<SendTarget>()).Where(t => t?.LastUsed != null).OrderByDescending(t => t.LastUsed).FirstOrDefault();

        /// <summary>What a terminal tool gets typed in: each path in double quotes, separated by spaces (never Enter).</summary>
        public static string PathsToType(IEnumerable<string> paths) =>
            string.Join(" ", (paths ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => "\"" + p.Trim() + "\""));
    }
}
