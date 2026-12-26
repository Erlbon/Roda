// Roda addition (new file, 26 Dec 2026). Licensed under the Apache License 2.0.
// The windows Roda may not move off a room's screen, and what the status panel says about them: one note for all the
// windows in the same room with the same reason, instead of one each. Plain C#, tested.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    internal sealed class UnmovableWindows
    {
        private sealed record Window(IntPtr Handle, string Title, string Room, bool Admin);

        private readonly List<Window> _windows = new List<Window>();
        private Dictionary<string, List<Window>> _told = new Dictionary<string, List<Window>>();

        public int Count => _windows.Count;
        public bool Contains(IntPtr h) => _windows.Any(w => w.Handle == h);
        public void Add(IntPtr h, string title, string room, bool admin) => _windows.Add(new Window(h, title, room, admin));

        /// <summary>Keeps only the windows this is true for.</summary>
        public void Keep(Func<IntPtr, bool> still) => _windows.RemoveAll(w => !still(w.Handle));

        /// <summary>Says what changed since the last time. A window that came posts the note anew. One that went only
        /// rewords it, so a note the user dismissed does not come back because a window closed.</summary>
        /// <param name="post">Key, title, message.</param>
        /// <param name="reword">Key, title, message.</param>
        /// <param name="gone">Key.</param>
        public void Tell(Action<string, string, string> post, Action<string, string, string> reword, Action<string> gone)
        {
            Dictionary<string, List<Window>> before = _told;
            _told = _windows.GroupBy(w => "feature-desktop-cannot-move:" + w.Room + (w.Admin ? ":admin" : "")).ToDictionary(g => g.Key, g => g.ToList());
            foreach (string key in before.Keys.Where(k => !_told.ContainsKey(k))) gone(key);
            foreach ((string key, List<Window> now) in _told)
            {
                bool more = !before.TryGetValue(key, out List<Window> was) || now.Except(was).Any();
                if (more) post(key, TitleOf(now), MessageOf(now));
                else if (now.Count < was.Count) reword(key, TitleOf(now), MessageOf(now));
            }
        }

        private static string TitleOf(List<Window> windows) => windows.Count == 1
            ? $"\"{windows[0].Title}\" stays on the {windows[0].Room} screen"
            : $"{windows.Count} windows stay on the {windows[0].Room} screen";

        private static string MessageOf(List<Window> windows)
        {
            bool admin = windows[0].Admin;
            if (windows.Count == 1)
                return admin
                    ? "It runs as administrator, so Windows does not let Roda move it. Drag it to another screen or minimise it; the room's windows stay in front of it meanwhile."
                    : "Windows did not let Roda move it. Drag it to another screen or minimise it; the room's windows stay in front of it meanwhile.";
            string why = admin
                ? "They run as administrator, so Windows does not let Roda move them. Drag them to another screen or minimise them; the room's windows stay in front of them meanwhile."
                : "Windows did not let Roda move them. Drag them to another screen or minimise them; the room's windows stay in front of them meanwhile.";
            return why + "\n" + string.Join("\n", windows.GroupBy(w => w.Title).Select(g => $"\"{g.Key}\"" + (g.Count() > 1 ? $" ({g.Count()})" : "")));
        }
    }
}
