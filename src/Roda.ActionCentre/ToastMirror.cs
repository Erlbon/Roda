// Roda addition (new file, 16 Dec 2026, cards 3270A-3277B; ROADMAP 1764, 1305). Licensed under the Apache License 2.0.
// Copies the toasts Windows has in its notification list into the status panel as alerts. Plain C#, no WPF and no Windows
// calls: the list is passed in (WindowsToastSource reads it) and removing a toast from Windows is a callback, so the rules
// are tested without a Windows notification system. Call it from the UI thread, like the alert store.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>One toast in Windows' notification list.</summary>
    public sealed class ToastInfo
    {
        public uint Id { get; set; }
        /// <summary>The sending app's AppUserModelId (what Windows' per-app settings are keyed by, and what opens the app);
        /// null when Windows does not say which app sent it.</summary>
        public string AppId { get; set; }
        /// <summary>The name of a sender Windows does not name: kept in English here, and translated where it is shown, so
        /// a list that names it keeps matching when Roda's language changes.</summary>
        public const string UnknownApp = "Unknown program";

        /// <summary>The sending app's name, as Windows shows it.</summary>
        public string App { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        /// <summary>When Windows got it, local time.</summary>
        public DateTime Time { get; set; }
    }

    public sealed class ToastMirror
    {
        public const string KeyPrefix = "wintoast:";

        private readonly AlertCenter _center;
        private readonly Func<string> _leaveOut, _urgent;
        private readonly Action<uint> _removeFromWindows;
        private readonly Action<string> _openApp;
        private readonly Dictionary<uint, Guid> _alertOf = new Dictionary<uint, Guid>();
        private readonly Dictionary<Guid, uint> _toastOf = new Dictionary<Guid, uint>();
        // Dismissed here and asked of Windows to remove: not posted again while Windows still lists it
        private readonly HashSet<uint> _removing = new HashSet<uint>();
        private bool _first = true;

        /// <param name="leaveOut">3273A: the apps to leave out, as saved text.</param>
        /// <param name="urgent">3272B: the apps whose toasts count as urgent, as saved text.</param>
        /// <param name="removeFromWindows">3270A: a toast dismissed in the panel is removed from Windows' list.</param>
        /// <param name="openApp">3276B: starts the app by its AppUserModelId.</param>
        public ToastMirror(AlertCenter center, Func<string> leaveOut, Func<string> urgent, Action<uint> removeFromWindows, Action<string> openApp)
        {
            _center = center;
            _leaveOut = leaveOut;
            _urgent = urgent;
            _removeFromWindows = removeFromWindows;
            _openApp = openApp;
            _center.Ended += OnEnded;
        }

        public void Stop() => _center.Ended -= OnEnded;

        /// <summary>Whether to ask Windows for its list: its store was written since the last time, or a moment ago (the list may come
        /// after the file), or ten minutes have passed, or there is no such file to go by.</summary>
        internal static bool MustRead(DateTime written, DateTime writtenThen, DateTime readAt, DateTime now) =>
            written != writtenThen || now - written < TimeSpan.FromSeconds(5) || now - readAt >= TimeSpan.FromMinutes(10) || written.Year == 1601;   // .NET's time of a missing file

        /// <summary>What is listed now, each read only the first time; one that could not be read (null) is tried again the next time.</summary>
        internal static List<ToastInfo> ReadNew<T>(Dictionary<uint, ToastInfo> known, IEnumerable<T> listed, Func<T, uint> idOf, Func<T, ToastInfo> read)
        {
            var now = new List<ToastInfo>();
            foreach (T one in listed)
            {
                uint id = idOf(one);
                if (!known.TryGetValue(id, out ToastInfo toast) && (toast = read(one)) != null) known[id] = toast;
                if (toast != null) now.Add(toast);
            }
            foreach (uint gone in known.Keys.Except(now.Select(t => t.Id)).ToList()) known.Remove(gone);
            return now;
        }

        /// <summary>Windows' list as it is now. Toasts that left it leave the panel (3270A); new ones come in. The first
        /// call brings in everything already waiting, listed only and never toasted (3275A).</summary>
        public void Sync(IReadOnlyList<ToastInfo> all)
        {
            SyncGroup(all.Where(IsGrouped).ToList());
            IReadOnlyList<ToastInfo> now = all.Where(t => !IsGrouped(t)).ToList();
            var ids = new HashSet<uint>(now.Select(t => t.Id));

            foreach (KeyValuePair<uint, Guid> gone in _alertOf.Where(p => !ids.Contains(p.Key)).ToList())
            {
                _alertOf.Remove(gone.Key);
                _toastOf.Remove(gone.Value);
                _center.Dismiss(gone.Value);
            }
            var listed = new HashSet<uint>(all.Select(t => t.Id));
            _removing.RemoveWhere(id => !listed.Contains(id));

            foreach (ToastInfo t in now)
            {
                if (_alertOf.ContainsKey(t.Id) || _removing.Contains(t.Id) || Listed(_leaveOut(), t)) continue;
                string appId = t.AppId;
                Alert alert = _center.Post(new Alert
                {
                    Key = KeyPrefix + t.Id,
                    Source = t.App,
                    Group = appId == null ? null : t.App,   // two unknown senders need not be the same program
                    Title = string.IsNullOrWhiteSpace(t.Title) ? t.App : t.Title,
                    Message = t.Body,
                    Colour = AlertColour.Blue,
                    Urgency = Listed(_urgent(), t) ? AlertUrgency.Urgent : AlertUrgency.Normal,
                    ActionText = "Open",
                    Act = appId == null ? null : () => _openApp(appId),
                    NeverToast = _first,
                    Created = t.Time,
                });
                _alertOf[t.Id] = alert.Id;
                _toastOf[alert.Id] = t.Id;
            }
            _first = false;
        }

        // Claude posts one toast per finished session; they pile up, so they are one alert a day: "Claude: 5 sessions".
        private const string GroupedApp = "Claude";
        private const int GroupLines = 6;
        private readonly Dictionary<uint, ToastInfo> _group = new Dictionary<uint, ToastInfo>();
        private readonly Dictionary<DateTime, Guid> _groupAlerts = new Dictionary<DateTime, Guid>();

        private bool IsGrouped(ToastInfo t) =>
            string.Equals(t.App, GroupedApp, StringComparison.OrdinalIgnoreCase) && !Listed(_leaveOut(), t);

        private void SyncGroup(IReadOnlyList<ToastInfo> now)
        {
            var ids = new HashSet<uint>(now.Select(t => t.Id));
            var changed = new HashSet<DateTime>();
            foreach (uint gone in _group.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                changed.Add(_group[gone].Time.Date);
                _group.Remove(gone);
            }

            var added = new HashSet<DateTime>();
            foreach (ToastInfo t in now.Where(t => !_group.ContainsKey(t.Id) && !_removing.Contains(t.Id)))
            {
                _group[t.Id] = t;
                added.Add(t.Time.Date);
            }

            foreach (DateTime day in changed.Union(added)) PostDay(day, added.Contains(day));
        }

        private void PostDay(DateTime day, bool added)
        {
            List<ToastInfo> list = _group.Values.Where(t => t.Time.Date == day).OrderByDescending(t => t.Time).ToList();
            if (list.Count == 0)
            {
                if (_groupAlerts.TryGetValue(day, out Guid empty)) _center.Dismiss(empty);
                return;
            }

            string Name(ToastInfo t) => string.IsNullOrWhiteSpace(t.Title) ? t.App : t.Title;
            List<string> lines = list.Take(GroupLines).Select(t => t.Time.ToString("HH:mm") + "  " + Name(t)).ToList();
            if (list.Count > GroupLines) lines.Add("and " + (list.Count - GroupLines) + " more");
            string appId = list[0].AppId;
            Alert alert = _center.Post(new Alert
            {
                Key = KeyPrefix + "group:" + GroupedApp + ":" + day.ToString("yyyyMMdd"),
                Source = GroupedApp,
                Title = list.Count == 1 ? Name(list[0]) : string.Format(Roda.Common.Localization.AutoTranslate.Text("{0}: {1} sessions"), GroupedApp, list.Count),
                Message = list.Count == 1 ? list[0].Body : string.Join("\n", lines),
                Colour = AlertColour.Blue,
                Urgency = Listed(_urgent(), list[0]) ? AlertUrgency.Urgent : AlertUrgency.Normal,
                ActionText = "Open",
                Act = () => _openApp(appId),
                NeverToast = _first || !added,
                Created = list[0].Time,
            });
            _groupAlerts[day] = alert.Id;
        }

        private void OnEnded(Alert alert, AlertEndReason reason)
        {
            foreach (DateTime day in _groupAlerts.Where(p => p.Value == alert.Id).Select(p => p.Key).ToList())
            {
                _groupAlerts.Remove(day);
                foreach (uint grouped in _group.Values.Where(t => t.Time.Date == day).Select(t => t.Id).ToList())
                {
                    _group.Remove(grouped);
                    _removing.Add(grouped);
                    _removeFromWindows(grouped);
                }
            }
            if (!_toastOf.TryGetValue(alert.Id, out uint id)) return;
            _toastOf.Remove(alert.Id);
            _alertOf.Remove(id);
            _removing.Add(id);
            _removeFromWindows(id);
        }

        /// <summary>The saved list is app names or ids separated by commas, semicolons or line breaks.</summary>
        public static bool Listed(string list, ToastInfo t)
        {
            if (string.IsNullOrWhiteSpace(list)) return false;
            return list.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Any(s => s.Length > 0 && (string.Equals(s, t.App, StringComparison.OrdinalIgnoreCase)
                                           || string.Equals(s, t.AppId, StringComparison.OrdinalIgnoreCase)
                                           || (t.App == ToastInfo.UnknownApp && string.Equals(s, Roda.Common.Localization.AutoTranslate.Text(ToastInfo.UnknownApp), StringComparison.OrdinalIgnoreCase))));   // typed as it is shown
        }
    }
}
